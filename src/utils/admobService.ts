import { getConfiguredAdMobIds, IS_DEBUG_WEB_BUILD } from './admob';

export interface AdMobShowResult {
  rewarded?: boolean;
  dismissed?: boolean;
  error?: string;
}

/**
 * Real billing & Remove Ads IAP are not configured in this project.
 * Local storage flags alone must never unlock ad removal or free rewards.
 */
export const IS_BILLING_CONFIGURED = false;

export function hasVerifiedAdRemoval(): boolean {
  return IS_BILLING_CONFIGURED && false;
}

// Check if running in native Capacitor environment with AdMobPlugin
export function isNativeAdMobAvailable(): boolean {
  try {
    const w = typeof window !== 'undefined' ? (window as any) : null;
    return !!(
      w &&
      w.Capacitor &&
      w.Capacitor.isNativePlatform() &&
      w.Capacitor.Plugins &&
      w.Capacitor.Plugins.AdMob
    );
  } catch {
    return false;
  }
}

let cachedNativeDebug: boolean | null = null;

/**
 * Queries Android native BuildConfig.DEBUG when running under Capacitor.
 * Release APKs always resolve to false; Debug APKs resolve to true.
 */
export async function detectNativeDebugBuild(): Promise<boolean> {
  if (cachedNativeDebug !== null) {
    return cachedNativeDebug;
  }
  if (!isNativeAdMobAvailable()) {
    cachedNativeDebug = IS_DEBUG_WEB_BUILD;
    return cachedNativeDebug;
  }
  try {
    const w = window as any;
    if (typeof w.Capacitor.Plugins.AdMob.getBuildConfig === 'function') {
      const res = await w.Capacitor.Plugins.AdMob.getBuildConfig();
      cachedNativeDebug = Boolean(res?.isDebug);
      return cachedNativeDebug;
    }
  } catch {}
  cachedNativeDebug = false;
  return cachedNativeDebug;
}

export function isDebugAdsUiAllowed(nativeIsDebug: boolean | null): boolean {
  if (IS_DEBUG_WEB_BUILD) return true;
  return nativeIsDebug === true;
}

export interface ShowRewardedOptions {
  onReward: () => void;
  onUnavailable?: () => void;
  onClosedEarly?: () => void;
  fallbackToModal?: () => void;
}

/**
 * Shows a rewarded video ad.
 * - Grants reward strictly once per SDK earned-reward callback.
 * - Does not grant reward if ad is closed early or unavailable.
 * - Does not fall back to simulated ad screens in release builds.
 */
export async function showRewardedVideoAd({
  onReward,
  onUnavailable,
  onClosedEarly,
  fallbackToModal,
}: ShowRewardedOptions): Promise<void> {
  let rewardedOnce = false;
  const grantOnce = () => {
    if (rewardedOnce) return;
    rewardedOnce = true;
    onReward();
  };

  if (isNativeAdMobAvailable()) {
    try {
      const w = window as any;
      const { rewardedId } = getConfiguredAdMobIds();
      const payload = rewardedId ? { adUnitId: rewardedId } : {};
      const res: AdMobShowResult = await w.Capacitor.Plugins.AdMob.showRewardedVideo(payload);

      if (res && res.rewarded === true) {
        grantOnce();
      } else {
        onClosedEarly?.();
      }
      return;
    } catch (err) {
      console.warn('Native AdMob showRewardedVideo unavailable:', err);
      onUnavailable?.();
      return;
    }
  }

  // Only allow simulated web ad modal in development / explicit debug builds
  if (IS_DEBUG_WEB_BUILD && fallbackToModal) {
    fallbackToModal();
    return;
  }

  onUnavailable?.();
}

/**
 * Shows an interstitial ad.
 * If native AdMob fails or is unavailable, always invokes onDismiss so next-level flow continues.
 */
export async function showInterstitialAd(
  onDismiss: () => void,
  fallbackToModal?: () => void
): Promise<void> {
  if (isNativeAdMobAvailable()) {
    try {
      const w = window as any;
      const { interstitialId } = getConfiguredAdMobIds();
      const payload = interstitialId ? { adUnitId: interstitialId } : {};
      await w.Capacitor.Plugins.AdMob.showInterstitial(payload);
    } catch (err) {
      console.warn('Native AdMob showInterstitial failed, continuing flow:', err);
    }
    onDismiss();
    return;
  }

  if (IS_DEBUG_WEB_BUILD && fallbackToModal) {
    fallbackToModal();
    return;
  }

  onDismiss();
}
