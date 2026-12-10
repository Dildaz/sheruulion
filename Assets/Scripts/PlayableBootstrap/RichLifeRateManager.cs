using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace SheruBhai.Bootstrap
{
    [Serializable]
    internal sealed class RateHistoryData
    {
        public List<long> PromptUnixTimestamps = new List<long>();
        public int LastPromptContractsCount = 0;
        public bool UserOpenedStoreReview = false;
    }

    /// <summary>
    /// Apple App Store policy-compliant rating manager for App ID 6845314685.
    /// - Automatic prompts strictly invoke Apple's native SKStoreReviewController
    ///   (no custom pre-prompt / review gating, no in-game rewards, never interrupts gameplay).
    /// - Enforces natural milestone triggers + 30-day cooldown + max 3 prompts / 365 days.
    /// - Exposes a user-initiated "Rate on App Store" deep link for Settings.
    /// </summary>
    public sealed class RichLifeRateManager : MonoBehaviour
    {
        public const string AppleAppId = "6845314685";
        public const string AppStoreWriteReviewUrl = "https://apps.apple.com/app/id6845314685?action=write-review";

        private const string PrefKey = "SheruBhai.RateHistory.v1";
        private const int MinContractsForFirstPrompt = 2;
        private const int MinContractsBetweenPrompts = 3;
        private const float MinSessionSecondsBeforePrompt = 90f;
        private const long CooldownSeconds = 30L * 24L * 3600L; // 30 days
        private const long YearSeconds = 365L * 24L * 3600L;
        private const int MaxPromptsPerYear = 3;

        private RateHistoryData _history;
        private float _sessionSeconds;
        private bool _promptedThisSession;
        private bool _pendingMilestonePrompt;
        private float _milestoneDelayTimer;

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void Sheru_RequestNativeAppStoreReview();
#endif

        private void Awake()
        {
            LoadHistory();
        }

        private void LoadHistory()
        {
            string raw = PlayerPrefs.GetString(PrefKey, "");
            if (!string.IsNullOrEmpty(raw))
            {
                try { _history = JsonUtility.FromJson<RateHistoryData>(raw); }
                catch { _history = null; }
            }
            if (_history == null) _history = new RateHistoryData();
            if (_history.PromptUnixTimestamps == null) _history.PromptUnixTimestamps = new List<long>();
        }

        private void SaveHistory()
        {
            PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(_history));
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Called after a natural positive milestone (contract completed or business acquired).
        /// Schedules a gentle native StoreKit review prompt when the player is idle/safe.
        /// </summary>
        public void NotifyPositiveMilestone(int totalContractsCompleted, int ownedBusinessesCount)
        {
            if (_promptedThisSession || _history.UserOpenedStoreReview) return;

            bool firstTimeEligible = _history.PromptUnixTimestamps.Count == 0 &&
                                     (totalContractsCompleted >= MinContractsForFirstPrompt || ownedBusinessesCount >= 2);
            bool repeatEligible = _history.PromptUnixTimestamps.Count > 0 &&
                                  totalContractsCompleted >= _history.LastPromptContractsCount + MinContractsBetweenPrompts;

            if (!firstTimeEligible && !repeatEligible) return;
            if (!IsWithinAppleQuota()) return;

            _pendingMilestonePrompt = true;
            _milestoneDelayTimer = 2.5f; // Wait briefly after victory toast before showing native sheet
        }

        public void Tick(bool canShowPromptNow, int totalContractsCompleted)
        {
            _sessionSeconds += Time.deltaTime;

            if (!_pendingMilestonePrompt || _promptedThisSession) return;
            if (_sessionSeconds < MinSessionSecondsBeforePrompt) return;
            if (!canShowPromptNow) return;

            _milestoneDelayTimer -= Time.deltaTime;
            if (_milestoneDelayTimer > 0f) return;

            _pendingMilestonePrompt = false;
            TriggerNativeStoreReview(totalContractsCompleted);
        }

        /// <summary>
        /// Triggers Apple's native SKStoreReviewController sheet (policy-compliant).
        /// </summary>
        private void TriggerNativeStoreReview(int totalContractsCompleted)
        {
            if (!IsWithinAppleQuota()) return;

            _promptedThisSession = true;
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            _history.PromptUnixTimestamps.Add(now);
            _history.LastPromptContractsCount = totalContractsCompleted;
            SaveHistory();

#if UNITY_IOS && !UNITY_EDITOR
            Sheru_RequestNativeAppStoreReview();
#else
            Debug.Log($"[RichLifeRateManager] Native iOS SKStoreReviewController prompt triggered (App ID: {AppleAppId}).");
#endif
        }

        /// <summary>
        /// Explicit user-initiated "Rate on App Store" button action in Settings.
        /// Opens Apple's official write-review URL for App ID 6845314685.
        /// </summary>
        public void OpenAppStoreReviewPage()
        {
            _history.UserOpenedStoreReview = true;
            SaveHistory();
            Application.OpenURL(AppStoreWriteReviewUrl);
        }

        private bool IsWithinAppleQuota()
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            _history.PromptUnixTimestamps.RemoveAll(ts => now - ts > YearSeconds);

            if (_history.PromptUnixTimestamps.Count >= MaxPromptsPerYear) return false;
            if (_history.PromptUnixTimestamps.Count > 0)
            {
                long last = _history.PromptUnixTimestamps[_history.PromptUnixTimestamps.Count - 1];
                if (now - last < CooldownSeconds) return false;
            }
            return true;
        }
    }
}
