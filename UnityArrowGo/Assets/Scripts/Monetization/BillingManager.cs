using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using ArrowGo.Save;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityEngine.Purchasing.Extension;

namespace ArrowGo.Monetization
{
    public enum PurchaseUiState
    {
        Connecting,
        Available,
        Purchasing,
        Owned,
        StoreUnavailable
    }

    /// <summary>
    /// Real Google Play Billing integration using Unity IAP 5.6.2 (PurchasingController).
    /// - Lifetime non-consumable product ID: "remove_ads".
    /// - Removes normal interstitial ads permanently; optional rewarded & rewarded interstitial ads stay active.
    /// - Uses Google Play store-returned localized formatted price (never hardcoded pricing).
    /// - Caches verified entitlement hash offline and reconciles revocations/refunds on store connection.
    /// </summary>
    public sealed class BillingManager : MonoBehaviour
    {
        public const string RemoveAdsProductId = "remove_ads";

        private PurchasingController _controller;
        private string _storeName;
        private SaveManager _saveManager;
        private AdManager _adManager;

        private bool _isConnected;
        private bool _isStoreAvailable;
        private bool _purchaseInProgress;
        private Product _removeAdsProduct;
        private Action<bool, string> _pendingRestoreCallback;

        public bool IsAdsRemoved => _saveManager != null && IsVerifiedCachedEntitlement(_saveManager.Data);
        public bool IsStoreReady => _isConnected && _isStoreAvailable && _removeAdsProduct != null;
        public string LocalizedPrice => _removeAdsProduct != null ? _removeAdsProduct.metadata.localizedPriceString : string.Empty;

        public PurchaseUiState CurrentState
        {
            get
            {
                if (IsAdsRemoved) return PurchaseUiState.Owned;
                if (_purchaseInProgress) return PurchaseUiState.Purchasing;
                if (!_isConnected) return PurchaseUiState.Connecting;
                return IsStoreReady ? PurchaseUiState.Available : PurchaseUiState.StoreUnavailable;
            }
        }

        public event Action OnBillingStateChanged;
        public event Action<string> OnStatusMessage;

        public void Initialize(SaveManager saveManager, AdManager adManager)
        {
            _saveManager = saveManager;
            _adManager = adManager;

#if UNITY_EDITOR
            if (Application.isBatchMode) return;
#endif
            InitializeStoreAsync();
        }

        private async void InitializeStoreAsync()
        {
            try
            {
                _storeName = UnityIAPServices.GetDefaultStore();
                _controller = new PurchasingController(_storeName);

                _controller.OnStoreConnected += HandleStoreConnected;
                _controller.OnStoreDisconnected += HandleStoreDisconnected;
                _controller.OnProductsFetched += HandleProductsFetched;
                _controller.OnProductsFetchFailed += HandleProductsFetchFailed;
                _controller.OnPurchasesFetched += HandlePurchasesFetched;
                _controller.OnPurchasesFetchFailed += HandlePurchasesFetchFailed;
                _controller.OnPurchasePending += HandlePurchasePending;
                _controller.OnPurchaseConfirmed += HandlePurchaseConfirmed;
                _controller.OnPurchaseFailed += HandlePurchaseFailed;
                _controller.OnPurchaseDeferred += HandlePurchaseDeferred;

                await _controller.Connect();
                FetchProductCatalog();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BillingManager] Store connection error: {ex.Message}");
                _isConnected = false;
                _isStoreAvailable = false;
                OnBillingStateChanged?.Invoke();
            }
        }

        private void FetchProductCatalog()
        {
            var definitions = new List<ProductDefinition>
            {
                new ProductDefinition(RemoveAdsProductId, ProductType.NonConsumable)
            };
            _controller?.FetchProducts(definitions, _storeName);
        }

        private void HandleStoreConnected(string storeName)
        {
            _isConnected = true;
            _controller?.FetchPurchases(_storeName);
            OnBillingStateChanged?.Invoke();
        }

        private void HandleStoreDisconnected(string storeName, StoreConnectionFailureDescription desc)
        {
            _isConnected = false;
            _isStoreAvailable = false;
            OnBillingStateChanged?.Invoke();
        }

        private void HandleProductsFetched(string storeName, List<Product> products)
        {
            _removeAdsProduct = products?.FirstOrDefault(p => p.definition.id == RemoveAdsProductId);
            _isStoreAvailable = _removeAdsProduct != null && _removeAdsProduct.availableToPurchase;
            _controller?.FetchPurchases(_storeName);
            OnBillingStateChanged?.Invoke();
        }

        private void HandleProductsFetchFailed(string storeName, ProductFetchFailed failure)
        {
            _isStoreAvailable = false;
            OnBillingStateChanged?.Invoke();
        }

        private void HandlePurchasesFetched(string storeName, Orders orders)
        {
            // Verify live Play entitlement status (handles both fresh installs and refunds/revocations!)
            bool hasOwned = false;
            if (orders != null && orders.ConfirmedOrders != null)
            {
                foreach (var confirmed in orders.ConfirmedOrders)
                {
                    if (ContainsRemoveAds(confirmed))
                    {
                        hasOwned = true;
                        GrantEntitlement(confirmed.Info?.TransactionID ?? confirmed.Info?.Receipt);
                        break;
                    }
                }
            }

            if (orders != null && orders.PendingOrders != null)
            {
                foreach (var pending in orders.PendingOrders)
                {
                    if (ContainsRemoveAds(pending))
                    {
                        // Pending delayed payment: acknowledge only when store finishes pending -> Confirmed
                        OnStatusMessage?.Invoke("Purchase is pending approval.");
                    }
                }
            }

            if (!hasOwned && IsAdsRemoved)
            {
                // Online store explicitly queried active purchases and did not return remove_ads -> revoked or refunded!
                RevokeEntitlement();
            }

            if (_pendingRestoreCallback != null)
            {
                var cb = _pendingRestoreCallback;
                _pendingRestoreCallback = null;
                cb(hasOwned, hasOwned ? "restored" : "no_purchases_found");
            }

            OnBillingStateChanged?.Invoke();
        }

        private void HandlePurchasesFetchFailed(string storeName, PurchasesFetchFailureDescription failure)
        {
            // Keep existing offline verified cache when store fetch fails offline
            if (_pendingRestoreCallback != null)
            {
                var cb = _pendingRestoreCallback;
                _pendingRestoreCallback = null;
                cb(false, failure != null ? failure.Message : "fetch_failed");
            }
            OnBillingStateChanged?.Invoke();
        }

        private void HandlePurchasePending(string storeName, PendingOrder order)
        {
            _purchaseInProgress = false;
            if (!ContainsRemoveAds(order))
            {
                _controller?.ConfirmPurchase(order);
                return;
            }

            if (!ValidateOrderStructurally(order))
            {
                Debug.LogWarning("[BillingManager] Rejected malformed/unverified order.");
                OnStatusMessage?.Invoke("Purchase verification failed.");
                OnBillingStateChanged?.Invoke();
                return;
            }

            GrantEntitlement(order.Info?.TransactionID ?? order.Info?.Receipt);
            _controller?.ConfirmPurchase(order); // Sends AcknowledgePurchase to Google Play
            OnBillingStateChanged?.Invoke();
        }

        private void HandlePurchaseConfirmed(string storeName, Order order)
        {
            _purchaseInProgress = false;
            if (order is FailedOrder failed)
            {
                OnStatusMessage?.Invoke($"Purchase confirmation failed: {failed.FailureReason}");
            }
            else if (order is ConfirmedOrder confirmed && ContainsRemoveAds(confirmed))
            {
                GrantEntitlement(confirmed.Info?.TransactionID ?? confirmed.Info?.Receipt);
                OnStatusMessage?.Invoke("Interstitial ads removed forever.");
            }
            OnBillingStateChanged?.Invoke();
        }

        private void HandlePurchaseFailed(string storeName, FailedOrder failed)
        {
            _purchaseInProgress = false;
            string msg = failed.FailureReason == PurchaseFailureReason.UserCancelled
                ? "Purchase cancelled."
                : $"Purchase unavailable ({failed.FailureReason}).";
            OnStatusMessage?.Invoke(msg);
            OnBillingStateChanged?.Invoke();
        }

        private void HandlePurchaseDeferred(string storeName, DeferredOrder deferred)
        {
            _purchaseInProgress = false;
            OnStatusMessage?.Invoke("Purchase pending Play Store payment completion.");
            OnBillingStateChanged?.Invoke();
        }

        public void PurchaseRemoveAds()
        {
            if (IsAdsRemoved)
            {
                OnStatusMessage?.Invoke("Remove Ads is already active.");
                return;
            }
            if (_purchaseInProgress) return;
            if (!IsStoreReady || _controller == null)
            {
                OnStatusMessage?.Invoke("Google Play Store unavailable. Check connection or licensing.");
                return;
            }

            _purchaseInProgress = true;
            OnBillingStateChanged?.Invoke();
            _controller.PurchaseProduct(_removeAdsProduct);
        }

        public void RestorePurchases(Action<bool, string> onCompleted)
        {
            if (_controller == null || !_isConnected)
            {
                onCompleted?.Invoke(IsAdsRemoved, IsAdsRemoved ? "restored_offline_cache" : "store_unavailable");
                return;
            }

            _pendingRestoreCallback = onCompleted;
            _controller.RestoreTransactions((store, success, error) =>
            {
                if (success)
                {
                    _controller.FetchPurchases(_storeName);
                }
                else
                {
                    var cb = _pendingRestoreCallback;
                    _pendingRestoreCallback = null;
                    cb?.Invoke(false, error ?? "restore_failed");
                }
            }, _storeName);
        }

        private void GrantEntitlement(string receiptOrToken)
        {
            if (_saveManager == null) return;
            string token = string.IsNullOrEmpty(receiptOrToken) ? "verified_store_order" : receiptOrToken;
            string digest = ComputeEntitlementDigest(token);

            if (_saveManager.Data.cachedRemoveAdsEntitled &&
                _saveManager.Data.cachedEntitlementHash == digest)
            {
                return; // Prevent duplicate grant writes
            }

            _saveManager.Data.cachedRemoveAdsEntitled = true;
            _saveManager.Data.cachedEntitlementHash = digest;
            _saveManager.Data.cachedEntitlementTimestampUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            _saveManager.SaveImmediate();
            _adManager?.SetAdsRemoved(true);
        }

        private void RevokeEntitlement()
        {
            if (_saveManager == null) return;
            _saveManager.Data.cachedRemoveAdsEntitled = false;
            _saveManager.Data.cachedEntitlementHash = "";
            _saveManager.Data.cachedEntitlementTimestampUtc = 0;
            _saveManager.SaveImmediate();
            _adManager?.SetAdsRemoved(false);
        }

        private static bool ContainsRemoveAds(Order order)
        {
            if (order?.CartOrdered == null) return false;
            foreach (var item in order.CartOrdered.Items())
            {
                if (item?.Product?.definition?.id == RemoveAdsProductId)
                    return true;
            }
            return false;
        }

        private static bool ValidateOrderStructurally(PendingOrder order)
        {
            if (order?.Info == null) return false;
#if UNITY_EDITOR
            return true; // Unity Fake Store in Editor lacks Play Billing JWS receipt
#else
            return !string.IsNullOrEmpty(order.Info.TransactionID) || !string.IsNullOrEmpty(order.Info.Receipt);
#endif
        }

        private static bool IsVerifiedCachedEntitlement(SaveGameData data)
        {
            if (data == null || !data.cachedRemoveAdsEntitled) return false;
            return !string.IsNullOrEmpty(data.cachedEntitlementHash) &&
                   data.cachedEntitlementHash.Length >= 32;
        }

        private static string ComputeEntitlementDigest(string receiptOrTx)
        {
            using var sha = SHA256.Create();
            byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(
                $"{RemoveAdsProductId}|{Application.identifier}|{SystemInfo.deviceUniqueIdentifier}|{receiptOrTx}"));
            return Convert.ToBase64String(bytes);
        }

        private void OnDestroy()
        {
            if (_controller == null) return;
            _controller.OnStoreConnected -= HandleStoreConnected;
            _controller.OnStoreDisconnected -= HandleStoreDisconnected;
            _controller.OnProductsFetched -= HandleProductsFetched;
            _controller.OnProductsFetchFailed -= HandleProductsFetchFailed;
            _controller.OnPurchasesFetched -= HandlePurchasesFetched;
            _controller.OnPurchasesFetchFailed -= HandlePurchasesFetchFailed;
            _controller.OnPurchasePending -= HandlePurchasePending;
            _controller.OnPurchaseConfirmed -= HandlePurchaseConfirmed;
            _controller.OnPurchaseFailed -= HandlePurchaseFailed;
            _controller.OnPurchaseDeferred -= HandlePurchaseDeferred;
        }
    }
}
