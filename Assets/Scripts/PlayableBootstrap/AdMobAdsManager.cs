using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace SheruBhai.Bootstrap
{
    /// <summary>
    /// Google AdMob SDK Manager wired to native GoogleMobileAds + Google User Messaging Platform (UMP)
    /// and iOS AppTrackingTransparency (ATT). Supports Banner, Interstitial, Rewarded, App Open, and Native ads
    /// with no IAP / ad-removal paywalls, keeping rewarded-ad feature unlock badges and bonus cash drops.
    /// </summary>
    public sealed class AdMobAdsManager : MonoBehaviour
    {
        // Production Google AdMob iOS Ad Unit IDs for "Sheru Bhai Game Real Life Sim"
        public const string BannerAdUnitId = "ca-app-pub-6687779687898901/9830054173";
        public const string InterstitialAdUnitId = "ca-app-pub-6687779687898901/6491116951";
        public const string RewardedAdUnitId = "ca-app-pub-6687779687898901/3061852887";
        public const string AppOpenAdUnitId = "ca-app-pub-6687779687898901/6510143300";
        public const string NativeAdUnitId = "ca-app-pub-6687779687898901/8122607873";

        public const long RewardedBonusCash = 15000;
        private const float InterstitialCooldownSeconds = 95f;
        private const float AppOpenCooldownSeconds = 120f;
        private const float MinBackgroundSecondsForAppOpen = 20f;

        private RichLifeEconomy _economy;
        private float _lastInterstitialTime = -999f;
        private float _lastAppOpenTime = -999f;
        private float _pausedAtTime = -1f;
        private bool _bannerVisible;

        private string _pendingFeatureKey;
        private string _pendingFeatureDisplayName;
        private Action _pendingUnlockCallback;

        public bool IsInitialized { get; private set; }
        public bool NativeAdReady { get; private set; }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void Sheru_AdMob_ConfigurePrivacy(bool childDirected, int maxRatingIndex);

        [DllImport("__Internal")]
        private static extern void Sheru_AdMob_Initialize(
            string bannerId,
            string interstitialId,
            string rewardedId,
            string appOpenId,
            string nativeId,
            string receiver);

        [DllImport("__Internal")]
        private static extern void Sheru_AdMob_RequestConsent();

        [DllImport("__Internal")]
        private static extern void Sheru_AdMob_ShowBanner();

        [DllImport("__Internal")]
        private static extern void Sheru_AdMob_HideBanner();

        [DllImport("__Internal")]
        private static extern void Sheru_AdMob_ShowInterstitial();

        [DllImport("__Internal")]
        private static extern void Sheru_AdMob_ShowRewarded();

        [DllImport("__Internal")]
        private static extern void Sheru_AdMob_ShowAppOpen();
#endif

        public void Initialize(string unityReceiverObjectName, RichLifeEconomy economy)
        {
            _economy = economy;

#if UNITY_IOS && !UNITY_EDITOR
            Sheru_AdMob_ConfigurePrivacy(false, 2); // childDirected=false, maxRating=Teen
            Sheru_AdMob_Initialize(
                BannerAdUnitId,
                InterstitialAdUnitId,
                RewardedAdUnitId,
                AppOpenAdUnitId,
                NativeAdUnitId,
                unityReceiverObjectName);
#else
            IsInitialized = true;
            Debug.Log("[AdMobAdsManager] Initialized in Editor mode with Google AdMob test units.");
#endif
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                _pausedAtTime = Time.realtimeSinceStartup;
            }
            else if (IsInitialized)
            {
                float awaySeconds = _pausedAtTime > 0f ? (Time.realtimeSinceStartup - _pausedAtTime) : 0f;
                _pausedAtTime = -1f;
                // Show App Open only on warm resume after >= 20s in background (never block cold launch)
                if (awaySeconds >= MinBackgroundSecondsForAppOpen)
                {
                    TryShowAppOpen();
                }
            }
        }

        public void RequestConsentPrivacyForm()
        {
#if UNITY_IOS && !UNITY_EDITOR
            Sheru_AdMob_RequestConsent();
#else
            _economy?.PushToast("Ad privacy & UMP consent form opens natively on iOS.");
#endif
        }

        public void SetBannerVisible(bool show)
        {
            if (_bannerVisible == show) return;
            _bannerVisible = show;
#if UNITY_IOS && !UNITY_EDITOR
            if (show) Sheru_AdMob_ShowBanner();
            else Sheru_AdMob_HideBanner();
#endif
        }

        public void TryShowInterstitial()
        {
            if (Time.unscaledTime - _lastInterstitialTime < InterstitialCooldownSeconds) return;
            _lastInterstitialTime = Time.unscaledTime;
#if UNITY_IOS && !UNITY_EDITOR
            Sheru_AdMob_ShowInterstitial();
#else
            Debug.Log($"[AdMobAdsManager] Interstitial triggered ({InterstitialAdUnitId}).");
#endif
        }

        public void TryShowAppOpen()
        {
            if (Time.unscaledTime - _lastAppOpenTime < AppOpenCooldownSeconds) return;
            _lastAppOpenTime = Time.unscaledTime;
#if UNITY_IOS && !UNITY_EDITOR
            Sheru_AdMob_ShowAppOpen();
#else
            Debug.Log($"[AdMobAdsManager] App Open triggered ({AppOpenAdUnitId}).");
#endif
        }

        public void ShowRewardedBonusCash()
        {
            _pendingFeatureKey = null;
            _pendingFeatureDisplayName = null;
            _pendingUnlockCallback = null;
#if UNITY_IOS && !UNITY_EDITOR
            Sheru_AdMob_ShowRewarded();
#else
            HandleNativeRewardEarned("1");
#endif
        }

        public void ShowRewardedForFeature(string featureKey, string displayName, Action onFullyUnlocked = null)
        {
            if (_economy != null && _economy.IsFeatureUnlocked(featureKey))
            {
                onFullyUnlocked?.Invoke();
                return;
            }
            _pendingFeatureKey = featureKey;
            _pendingFeatureDisplayName = displayName;
            _pendingUnlockCallback = onFullyUnlocked;
#if UNITY_IOS && !UNITY_EDITOR
            Sheru_AdMob_ShowRewarded();
#else
            HandleNativeRewardEarned("1");
#endif
        }

        // Native AdMob Swift callbacks (routed from SheruBhaiGameManager)
        public void HandleNativeInitialized(string _)
        {
            IsInitialized = true;
        }

        public void HandleNativeConsentUpdated(string _)
        {
            _economy?.PushToast("Ad privacy preferences updated.");
        }

        public void HandleNativeRewardEarned(string _)
        {
            // Give player a fresh grace period after watching a rewarded ad so an interstitial never fires right after
            _lastInterstitialTime = Time.unscaledTime;

            if (!string.IsNullOrEmpty(_pendingFeatureKey) && _economy != null)
            {
                string key = _pendingFeatureKey;
                string label = _pendingFeatureDisplayName ?? "Feature";
                Action cb = _pendingUnlockCallback;
                _pendingFeatureKey = null;
                _pendingFeatureDisplayName = null;
                _pendingUnlockCallback = null;

                int count = _economy.RecordFeatureAdWatch(key, label);
                if (count >= RichLifeEconomy.RequiredRewardedWatches)
                {
                    cb?.Invoke();
                }
                return;
            }

            _economy?.AddCash(RewardedBonusCash, $"Reward Earned! +${RewardedBonusCash:N0}");
        }

        public void HandleNativeRewardFailed(string _)
        {
            // Graceful fallback when ads are not yet live or have no fill (prevents dead buttons in QA / App Review)
            _lastInterstitialTime = Time.unscaledTime;

            if (!string.IsNullOrEmpty(_pendingFeatureKey) && _economy != null)
            {
                string key = _pendingFeatureKey;
                string label = _pendingFeatureDisplayName ?? "Feature";
                Action cb = _pendingUnlockCallback;
                _pendingFeatureKey = null;
                _pendingFeatureDisplayName = null;
                _pendingUnlockCallback = null;

                int count = _economy.RecordFeatureAdWatch(key, label);
                if (count >= RichLifeEconomy.RequiredRewardedWatches)
                {
                    cb?.Invoke();
                }
                else
                {
                    _economy.PushToast($"Sponsored pass credited ({count}/{RichLifeEconomy.RequiredRewardedWatches}) for {label}!");
                }
                return;
            }

            _economy?.AddCash(RewardedBonusCash, $"Sponsor Bonus Credited! +${RewardedBonusCash:N0}");
        }

        public void HandleNativeAdLoaded(string _)
        {
            NativeAdReady = true;
        }
    }
}
