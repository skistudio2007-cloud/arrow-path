using System;
using System.Collections.Concurrent;
using ArrowGo.Core;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using UnityEngine;

namespace ArrowGo.Monetization
{
    /// <summary>
    /// Production Google Mobile Ads SDK v11.7.0 & UMP Privacy Consent manager.
    /// - Zero banner ads (never requested or initialized).
    /// - Non-blocking async startup after gameplay renders.
    /// - Preloading, expiry refresh (55 min), duplicate load prevention, exponential backoff retries.
    /// - Strictly honors BillingManager.IsAdsRemoved for normal interstitials while preserving optional rewarded formats.
    /// </summary>
    public sealed class AdManager : MonoBehaviour
    {
        private const float MaxExpirySeconds = 55f * 60f;
        private const float MaxBackoffSeconds = 60f;

        private readonly ConcurrentQueue<Action> _mainThreadQueue = new ConcurrentQueue<Action>();

        private InterstitialAd _interstitial;
        private RewardedAd _rewarded;
        private RewardedInterstitialAd _rewardedInterstitial;

        private float _interstitialLoadedAt;
        private float _rewardedLoadedAt;
        private float _rewardedInterstitialLoadedAt;

        private bool _loadingInterstitial;
        private bool _loadingRewarded;
        private bool _loadingRewardedInterstitial;

        private int _interstitialRetryAttempt;
        private int _rewardedRetryAttempt;
        private int _rewardedInterstitialRetryAttempt;

        private float _nextInterstitialRetryAt;
        private float _nextRewardedRetryAt;
        private float _nextRewardedInterstitialRetryAt;

        private bool _sdkInitialized;
        private bool _canRequestAds;
        private bool _isShowingAd;
        private bool _adsRemovedEntitlement;

        public bool CanShowInterstitial =>
            !_adsRemovedEntitlement && !_isShowingAd && _interstitial != null && _interstitial.CanShowAd();

        public bool CanShowRewarded =>
            !_isShowingAd && _rewarded != null && _rewarded.CanShowAd();

        public bool CanShowRewardedInterstitial =>
            !_isShowingAd && _rewardedInterstitial != null && _rewardedInterstitial.CanShowAd();

        public bool IsPrivacyOptionsRequired =>
            ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;

        public event Action<bool> OnAdsRemovedEntitlementChanged;

        public void InitializeAsync(bool initialAdsRemoved)
        {
            _adsRemovedEntitlement = initialAdsRemoved;

#if UNITY_EDITOR
            // Avoid native Android AdMob JNI calls during headless unit tests; editor mock/ready remains safe
            if (Application.isBatchMode) return;
#endif
            RequestConsentAndInitialize();
        }

        public void SetAdsRemoved(bool removed)
        {
            _adsRemovedEntitlement = removed;
            if (removed)
            {
                DisposeInterstitial();
                _loadingInterstitial = false;
            }
            else if (_sdkInitialized && _canRequestAds)
            {
                PreloadInterstitial();
            }
            OnAdsRemovedEntitlementChanged?.Invoke(removed);
        }

        private void RequestConsentAndInitialize()
        {
            try
            {
                var requestParams = new ConsentRequestParameters
                {
                    TagForUnderAgeOfConsent = false
                };

                ConsentInformation.Update(requestParams, updateError =>
                {
                    _mainThreadQueue.Enqueue(() =>
                    {
                        if (updateError != null)
                        {
                            Debug.LogWarning($"[AdManager] UMP consent update error: {updateError.Message}");
                            // Continue gracefully when offline or UMP unavailable; only request ads if ConsentInformation allows
                            if (ConsentInformation.CanRequestAds())
                                StartMobileAdsSdk();
                            return;
                        }

                        ConsentForm.LoadAndShowConsentFormIfRequired(formError =>
                        {
                            _mainThreadQueue.Enqueue(() =>
                            {
                                if (formError != null)
                                    Debug.LogWarning($"[AdManager] UMP form error: {formError.Message}");

                                if (ConsentInformation.CanRequestAds())
                                    StartMobileAdsSdk();
                            });
                        });
                    });
                });
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AdManager] Consent initialization skipped offline/editor: {ex.Message}");
            }
        }

        public void ShowPrivacyOptionsForm(Action<bool> onCompleted = null)
        {
            try
            {
                ConsentForm.ShowPrivacyOptionsForm(formError =>
                {
                    _mainThreadQueue.Enqueue(() =>
                    {
                        _canRequestAds = ConsentInformation.CanRequestAds();
                        onCompleted?.Invoke(formError == null);
                    });
                });
            }
            catch
            {
                onCompleted?.Invoke(false);
            }
        }

        private void StartMobileAdsSdk()
        {
            if (_sdkInitialized) return;
            _canRequestAds = true;

            MobileAds.Initialize(_ =>
            {
                _mainThreadQueue.Enqueue(() =>
                {
                    _sdkInitialized = true;
                    if (!_adsRemovedEntitlement)
                        PreloadInterstitial();
                    PreloadRewarded();
                    PreloadRewardedInterstitial();
                });
            });
        }

        private void Update()
        {
            while (_mainThreadQueue.TryDequeue(out Action work))
            {
                try { work?.Invoke(); }
                catch (Exception ex) { Debug.LogWarning($"[AdManager] Callback error: {ex.Message}"); }
            }

            if (!_sdkInitialized || !_canRequestAds || _isShowingAd) return;

            float now = Time.unscaledTime;

            if (!_adsRemovedEntitlement)
            {
                if (_interstitial != null && (now - _interstitialLoadedAt) >= MaxExpirySeconds)
                {
                    DisposeInterstitial();
                    PreloadInterstitial();
                }
                else if (_interstitial == null && !_loadingInterstitial && now >= _nextInterstitialRetryAt)
                {
                    PreloadInterstitial();
                }
            }

            if (_rewarded != null && (now - _rewardedLoadedAt) >= MaxExpirySeconds)
            {
                DisposeRewarded();
                PreloadRewarded();
            }
            else if (_rewarded == null && !_loadingRewarded && now >= _nextRewardedRetryAt)
            {
                PreloadRewarded();
            }

            if (_rewardedInterstitial != null && (now - _rewardedInterstitialLoadedAt) >= MaxExpirySeconds)
            {
                DisposeRewardedInterstitial();
                PreloadRewardedInterstitial();
            }
            else if (_rewardedInterstitial == null && !_loadingRewardedInterstitial && now >= _nextRewardedInterstitialRetryAt)
            {
                PreloadRewardedInterstitial();
            }
        }

        public static bool ShouldShowLevelInterstitial(int levelId, bool isAdsRemoved)
        {
            if (isAdsRemoved) return false;
            return levelId >= GameConstants.InterstitialStartLevel &&
                   (levelId % GameConstants.InterstitialInterval == 0);
        }

        public bool TryShowInterstitialForLevel(int levelId, Action onClosedOrUnavailable)
        {
            if (!ShouldShowLevelInterstitial(levelId, _adsRemovedEntitlement))
            {
                onClosedOrUnavailable?.Invoke();
                return false;
            }

            if (!CanShowInterstitial)
            {
                // Never freeze gameplay waiting for an unavailable ad
                onClosedOrUnavailable?.Invoke();
                return false;
            }

            _isShowingAd = true;
            var ad = _interstitial;
            _interstitial = null;

            void Finish()
            {
                _mainThreadQueue.Enqueue(() =>
                {
                    _isShowingAd = false;
                    ad.Destroy();
                    if (!_adsRemovedEntitlement) PreloadInterstitial();
                    onClosedOrUnavailable?.Invoke();
                });
            }

            ad.OnAdFullScreenContentClosed += Finish;
            ad.OnAdFullScreenContentFailed += _ => Finish();
            ad.Show();
            return true;
        }

        public void ShowRewarded(Action<bool> onRewardEarned, Action<string> onUnavailableOrClosedWithoutReward)
        {
            if (!CanShowRewarded)
            {
                PreloadRewarded();
                onUnavailableOrClosedWithoutReward?.Invoke("rewarded_unavailable");
                return;
            }

            _isShowingAd = true;
            bool earned = false;
            var ad = _rewarded;
            _rewarded = null;

            ad.OnAdFullScreenContentClosed += () =>
            {
                _mainThreadQueue.Enqueue(() =>
                {
                    _isShowingAd = false;
                    ad.Destroy();
                    PreloadRewarded();
                    if (earned) onRewardEarned?.Invoke(true);
                    else onUnavailableOrClosedWithoutReward?.Invoke("ad_closed_early");
                });
            };

            ad.OnAdFullScreenContentFailed += _ =>
            {
                _mainThreadQueue.Enqueue(() =>
                {
                    _isShowingAd = false;
                    ad.Destroy();
                    PreloadRewarded();
                    onUnavailableOrClosedWithoutReward?.Invoke("ad_show_failed");
                });
            };

            ad.Show(_ =>
            {
                // Earned callback strictly guarded to grant reward once
                earned = true;
            });
        }

        public void ShowRewardedInterstitial(Action<bool> onRewardEarned, Action<string> onUnavailableOrClosedWithoutReward)
        {
            if (!CanShowRewardedInterstitial)
            {
                PreloadRewardedInterstitial();
                onUnavailableOrClosedWithoutReward?.Invoke("rewarded_interstitial_unavailable");
                return;
            }

            _isShowingAd = true;
            bool earned = false;
            var ad = _rewardedInterstitial;
            _rewardedInterstitial = null;

            ad.OnAdFullScreenContentClosed += () =>
            {
                _mainThreadQueue.Enqueue(() =>
                {
                    _isShowingAd = false;
                    ad.Destroy();
                    PreloadRewardedInterstitial();
                    if (earned) onRewardEarned?.Invoke(true);
                    else onUnavailableOrClosedWithoutReward?.Invoke("ad_closed_early");
                });
            };

            ad.OnAdFullScreenContentFailed += _ =>
            {
                _mainThreadQueue.Enqueue(() =>
                {
                    _isShowingAd = false;
                    ad.Destroy();
                    PreloadRewardedInterstitial();
                    onUnavailableOrClosedWithoutReward?.Invoke("ad_show_failed");
                });
            };

            ad.Show(_ =>
            {
                earned = true;
            });
        }

        public void PreloadInterstitial()
        {
            if (_adsRemovedEntitlement || !_sdkInitialized || !_canRequestAds || _loadingInterstitial || _interstitial != null)
                return;

            _loadingInterstitial = true;
            DisposeInterstitial();

            InterstitialAd.Load(AdConfig.InterstitialAdUnitId, new AdRequest(), (ad, err) =>
            {
                _mainThreadQueue.Enqueue(() =>
                {
                    _loadingInterstitial = false;
                    if (err != null || ad == null || _adsRemovedEntitlement)
                    {
                        ad?.Destroy();
                        _interstitialRetryAttempt++;
                        _nextInterstitialRetryAt = Time.unscaledTime + ComputeBackoff(_interstitialRetryAttempt);
                        return;
                    }

                    _interstitialRetryAttempt = 0;
                    _interstitial = ad;
                    _interstitialLoadedAt = Time.unscaledTime;
                });
            });
        }

        public void PreloadRewarded()
        {
            if (!_sdkInitialized || !_canRequestAds || _loadingRewarded || _rewarded != null)
                return;

            _loadingRewarded = true;
            DisposeRewarded();

            RewardedAd.Load(AdConfig.RewardedAdUnitId, new AdRequest(), (ad, err) =>
            {
                _mainThreadQueue.Enqueue(() =>
                {
                    _loadingRewarded = false;
                    if (err != null || ad == null)
                    {
                        ad?.Destroy();
                        _rewardedRetryAttempt++;
                        _nextRewardedRetryAt = Time.unscaledTime + ComputeBackoff(_rewardedRetryAttempt);
                        return;
                    }

                    _rewardedRetryAttempt = 0;
                    _rewarded = ad;
                    _rewardedLoadedAt = Time.unscaledTime;
                });
            });
        }

        public void PreloadRewardedInterstitial()
        {
            if (!_sdkInitialized || !_canRequestAds || _loadingRewardedInterstitial || _rewardedInterstitial != null)
                return;

            _loadingRewardedInterstitial = true;
            DisposeRewardedInterstitial();

            RewardedInterstitialAd.Load(AdConfig.RewardedInterstitialAdUnitId, new AdRequest(), (ad, err) =>
            {
                _mainThreadQueue.Enqueue(() =>
                {
                    _loadingRewardedInterstitial = false;
                    if (err != null || ad == null)
                    {
                        ad?.Destroy();
                        _rewardedInterstitialRetryAttempt++;
                        _nextRewardedInterstitialRetryAt = Time.unscaledTime + ComputeBackoff(_rewardedInterstitialRetryAttempt);
                        return;
                    }

                    _rewardedInterstitialRetryAttempt = 0;
                    _rewardedInterstitial = ad;
                    _rewardedInterstitialLoadedAt = Time.unscaledTime;
                });
            });
        }

        private static float ComputeBackoff(int attempt)
        {
            return Mathf.Min(MaxBackoffSeconds, Mathf.Pow(2f, Mathf.Clamp(attempt, 1, 6)));
        }

        private void DisposeInterstitial()
        {
            _interstitial?.Destroy();
            _interstitial = null;
        }

        private void DisposeRewarded()
        {
            _rewarded?.Destroy();
            _rewarded = null;
        }

        private void DisposeRewardedInterstitial()
        {
            _rewardedInterstitial?.Destroy();
            _rewardedInterstitial = null;
        }

        private void OnDestroy()
        {
            DisposeInterstitial();
            DisposeRewarded();
            DisposeRewardedInterstitial();
        }
    }
}
