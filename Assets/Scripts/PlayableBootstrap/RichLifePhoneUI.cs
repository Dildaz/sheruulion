using System;
using UnityEngine;

namespace SheruBhai.Bootstrap
{
    /// <summary>
    /// Redesigned Midnight-Slate & Electric-Cyan "Rich Life Empire" smartphone overlay
    /// with 4 tabs: Contracts, Business Empire, Unlock Badges & Milestones, and Settings.
    /// Zero IAP; powered by AdMob Rewarded Ads and gameplay progression.
    /// </summary>
    public sealed class RichLifePhoneUI
    {
        public bool IsOpen { get; set; }
        private int _activeTab; // 0=Contracts, 1=Empire, 2=Badges, 3=Settings
        private Vector2 _scroll;

        public void OpenToTab(int tabIndex)
        {
            _activeTab = Mathf.Clamp(tabIndex, 0, 3);
            IsOpen = true;
        }

        public void Draw(
            float vw,
            float vh,
            bool isCityScene,
            RichLifeEconomy economy,
            RichLifeMissions missions,
            RichLifeRateManager rateManager,
            AdMobAdsManager adMob,
            SheruBhaiAudioManager audio,
            SheruBhaiTouchInput touch,
            Vector3 playerPos,
            GUIStyle panelStyle,
            GUIStyle cardStyle,
            GUIStyle titleStyle,
            GUIStyle subtitleStyle,
            GUIStyle labelStyle,
            GUIStyle btnStyle,
            GUIStyle primaryBtnStyle,
            Action onGoToCity,
            Action onGoToGarage,
            Action<string> onConciergeSummon)
        {
            if (!IsOpen || economy == null) return;

            float w = Mathf.Min(720f, vw - 44f);
            float h = Mathf.Min(560f, vh - 56f);
            Rect rect = new Rect((vw - w) * 0.5f, (vh - h) * 0.5f, w, h);

            GUILayout.BeginArea(rect, panelStyle);

            // Header bar
            GUILayout.BeginHorizontal();
            GUILayout.Label("SHERU BHAI  |  EMPIRE OS", titleStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label($"BADGES {economy.GetUnlockedBadgeCount()}/{RichLifeEconomy.MilestoneBadges.Length}", subtitleStyle);
            GUILayout.Space(12);
            GUILayout.Label($"${economy.Data.Cash:N0}", titleStyle);
            GUILayout.Space(10);
            if (GUILayout.Button("X CLOSE", btnStyle, GUILayout.Width(86)))
            {
                audio?.PlayClick();
                IsOpen = false;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(8);

            // 4-Tab Navigation Bar
            GUILayout.BeginHorizontal();
            DrawTabButton("CONTRACTS", 0, audio, btnStyle, primaryBtnStyle);
            DrawTabButton("EMPIRE", 1, audio, btnStyle, primaryBtnStyle);
            DrawTabButton("BADGES", 2, audio, btnStyle, primaryBtnStyle);
            DrawTabButton("SETTINGS", 3, audio, btnStyle, primaryBtnStyle);
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            _scroll = GUILayout.BeginScrollView(_scroll);

            if (_activeTab == 0)
            {
                DrawContractsTab(isCityScene, economy, missions, adMob, audio, playerPos, cardStyle, subtitleStyle, labelStyle, btnStyle, primaryBtnStyle, onGoToCity);
            }
            else if (_activeTab == 1)
            {
                DrawEmpireTab(economy, audio, cardStyle, subtitleStyle, labelStyle, btnStyle, primaryBtnStyle);
            }
            else if (_activeTab == 2)
            {
                DrawBadgesTab(isCityScene, economy, adMob, audio, cardStyle, subtitleStyle, labelStyle, btnStyle, primaryBtnStyle, onConciergeSummon);
            }
            else
            {
                DrawSettingsTab(economy, rateManager, adMob, audio, touch, cardStyle, subtitleStyle, labelStyle, btnStyle, primaryBtnStyle, onGoToGarage);
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawTabButton(string label, int index, SheruBhaiAudioManager audio, GUIStyle btnStyle, GUIStyle primaryBtnStyle)
        {
            if (GUILayout.Button(label, _activeTab == index ? primaryBtnStyle : btnStyle, GUILayout.Height(36)))
            {
                audio?.PlayClick();
                _activeTab = index;
                _scroll = Vector2.zero;
            }
        }

        private void DrawContractsTab(
            bool isCityScene,
            RichLifeEconomy economy,
            RichLifeMissions missions,
            AdMobAdsManager adMob,
            SheruBhaiAudioManager audio,
            Vector3 playerPos,
            GUIStyle cardStyle,
            GUIStyle subtitleStyle,
            GUIStyle labelStyle,
            GUIStyle btnStyle,
            GUIStyle primaryBtnStyle,
            Action onGoToCity)
        {
            // Rewarded Cash Bonus Card (AdMob Rewarded Ad)
            if (adMob != null)
            {
                GUILayout.BeginHorizontal(cardStyle);
                GUILayout.BeginVertical();
                GUILayout.Label("Sponsor Cash Drop (AdMob Rewarded)", subtitleStyle);
                GUILayout.Label($"Watch a short video to claim +${AdMobAdsManager.RewardedBonusCash:N0} instant cash.", labelStyle);
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();
                if (GUILayout.Button($"CLAIM\n+${AdMobAdsManager.RewardedBonusCash:N0}", primaryBtnStyle, GUILayout.Width(122), GUILayout.Height(46)))
                {
                    audio?.PlayClick();
                    adMob.ShowRewardedBonusCash();
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(8);
            }

            if (economy.Data.ContractStreak > 0)
            {
                int bonusPct = Mathf.Min(40, (economy.Data.ContractStreak - 1) * 10);
                GUILayout.BeginHorizontal(cardStyle);
                GUILayout.Label($"HUSTLE STREAK: {economy.Data.ContractStreak}x  |  Active Payout Bonus: +{bonusPct}%", subtitleStyle);
                GUILayout.EndHorizontal();
                GUILayout.Space(6);
            }

            if (!isCityScene || missions == null)
            {
                GUILayout.BeginVertical(cardStyle);
                GUILayout.Label("Open-World Contracts", subtitleStyle);
                GUILayout.Label("Enter the Open-World City to run luxury deliveries, street races, real estate tours, and helicopter air drops.", labelStyle);
                GUILayout.Space(8);
                if (GUILayout.Button("LAUNCH OPEN-WORLD CITY", primaryBtnStyle, GUILayout.Height(40)))
                {
                    audio?.PlayClick();
                    IsOpen = false;
                    onGoToCity?.Invoke();
                }
                GUILayout.EndVertical();
                return;
            }

            if (missions.HasActiveContract)
            {
                GUILayout.BeginVertical(cardStyle);
                GUILayout.Label($"ACTIVE: {missions.ActiveTitle} (Step {missions.CurrentStep}/{missions.TotalSteps})", subtitleStyle);
                GUILayout.Label($"Reward: ${missions.ActiveReward:N0}  •  Follow the glowing sky beacon!", labelStyle);
                GUILayout.Space(4);
                if (GUILayout.Button("CANCEL ACTIVE CONTRACT", btnStyle, GUILayout.Width(210)))
                {
                    audio?.PlayClick();
                    missions.CancelContract();
                }
                GUILayout.EndVertical();
                GUILayout.Space(8);
            }

            DrawContractCard("Luxury Delivery", "Deliver a luxury ride to the city landmark before time runs out.", "$18,000 + Speed Bonus", ContractType.VipDelivery, null, economy, missions, adMob, audio, playerPos, cardStyle, subtitleStyle, labelStyle, btnStyle, primaryBtnStyle);
            DrawContractCard("Real Estate Tour", "Relaxed inspection tour of 3 prime luxury properties (no timer).", "$22,000", ContractType.PropertyTour, null, economy, missions, adMob, audio, playerPos, cardStyle, subtitleStyle, labelStyle, btnStyle, primaryBtnStyle);
            DrawContractCard("City Street Run", "High-stakes street race through 4 downtown checkpoints.", "$28,000 + Speed Bonus", ContractType.StreetRun, "contract:streetrun", economy, missions, adMob, audio, playerPos, cardStyle, subtitleStyle, labelStyle, btnStyle, primaryBtnStyle);
            DrawContractCard("Executive Air Drop", "Private helicopter mission through 3 sky rings.", "$35,000 + Speed Bonus", ContractType.ExecutiveAirDrop, "contract:airdrop", economy, missions, adMob, audio, playerPos, cardStyle, subtitleStyle, labelStyle, btnStyle, primaryBtnStyle);
        }

        private void DrawContractCard(
            string title,
            string desc,
            string rewardText,
            ContractType type,
            string lockKey,
            RichLifeEconomy economy,
            RichLifeMissions missions,
            AdMobAdsManager adMob,
            SheruBhaiAudioManager audio,
            Vector3 playerPos,
            GUIStyle cardStyle,
            GUIStyle subtitleStyle,
            GUIStyle labelStyle,
            GUIStyle btnStyle,
            GUIStyle primaryBtnStyle)
        {
            bool unlocked = string.IsNullOrEmpty(lockKey) || economy.IsFeatureUnlocked(lockKey);
            int watched = string.IsNullOrEmpty(lockKey) ? 0 : economy.GetFeatureAdWatches(lockKey);

            GUILayout.BeginHorizontal(cardStyle);
            GUILayout.BeginVertical();
            string badge = string.IsNullOrEmpty(lockKey) ? "FREE" : (unlocked ? "UNLOCKED" : $"LOCKED {watched}/{RichLifeEconomy.RequiredRewardedWatches}");
            GUILayout.Label($"{title}   [{badge}]", subtitleStyle);
            GUILayout.Label(desc, labelStyle);
            GUILayout.Label($"Payout: {rewardText}", labelStyle);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            if (unlocked)
            {
                if (GUILayout.Button("START", primaryBtnStyle, GUILayout.Width(118), GUILayout.Height(46)))
                {
                    audio?.PlayClick();
                    missions.StartContract(type, playerPos);
                    IsOpen = false;
                }
            }
            else
            {
                if (GUILayout.Button($"WATCH AD\n({watched}/{RichLifeEconomy.RequiredRewardedWatches})", btnStyle, GUILayout.Width(124), GUILayout.Height(46)))
                {
                    audio?.PlayClick();
                    adMob?.ShowRewardedForFeature(lockKey, title, () =>
                    {
                        missions.StartContract(type, playerPos);
                        IsOpen = false;
                    });
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
        }

        private void DrawEmpireTab(
            RichLifeEconomy economy,
            SheruBhaiAudioManager audio,
            GUIStyle cardStyle,
            GUIStyle subtitleStyle,
            GUIStyle labelStyle,
            GUIStyle btnStyle,
            GUIStyle primaryBtnStyle)
        {
            int totalIncome = economy.GetTotalPassiveIncome();
            GUILayout.Label($"Passive Empire Income: +${totalIncome:N0} every 25s  •  Net Worth: ${economy.GetNetWorth():N0}", subtitleStyle);
            GUILayout.Space(6);

            foreach (var b in RichLifeEconomy.Businesses)
            {
                int lvl = economy.GetBusinessLevel(b.Id);
                int nextCost = economy.GetNextBusinessCost(b);
                int curIncome = economy.GetBusinessIncome(b);
                bool maxed = lvl >= b.MaxLevel;
                bool canAfford = economy.Data.Cash >= nextCost;

                GUILayout.BeginHorizontal(cardStyle);
                GUILayout.BeginVertical();
                GUILayout.Label($"{b.Name}  (Lv. {lvl}/{b.MaxLevel})", subtitleStyle);
                GUILayout.Label(b.Tagline, labelStyle);
                GUILayout.Label(lvl > 0
                    ? $"Earning: +${curIncome:N0}/25s  ->  Next: +${b.BaseIncomePerCycle * (lvl + 1):N0}/25s"
                    : $"Starts at: +${b.BaseIncomePerCycle:N0}/25s", labelStyle);
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();

                if (maxed)
                {
                    GUILayout.Label("MAXED", subtitleStyle, GUILayout.Width(120));
                }
                else
                {
                    string action = lvl == 0 ? $"BUY\n${nextCost:N0}" : $"UPGRADE\n${nextCost:N0}";
                    if (GUILayout.Button(action, canAfford ? primaryBtnStyle : btnStyle, GUILayout.Width(126), GUILayout.Height(46)))
                    {
                        if (!economy.TryUpgradeBusiness(b))
                        {
                            audio?.PlayClick();
                            economy.PushToast($"Need ${nextCost:N0} cash!");
                        }
                    }
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(6);
            }
        }

        private void DrawBadgesTab(
            bool isCityScene,
            RichLifeEconomy economy,
            AdMobAdsManager adMob,
            SheruBhaiAudioManager audio,
            GUIStyle cardStyle,
            GUIStyle subtitleStyle,
            GUIStyle labelStyle,
            GUIStyle btnStyle,
            GUIStyle primaryBtnStyle,
            Action<string> onConciergeSummon)
        {
            GUILayout.Label("REWARDED AD UNLOCK BADGES (WATCH 3 ADS TO UNLOCK FOREVER)", subtitleStyle);
            GUILayout.Space(4);

            DrawAdUnlockBadgeRow(economy, adMob, audio, "concierge:bodyguards", "Bodyguard Squad", "Summon 2 loyal bodyguards in the city", isCityScene ? "SUMMON" : null, cardStyle, subtitleStyle, labelStyle, btnStyle, primaryBtnStyle, () => onConciergeSummon?.Invoke("bodyguards"));
            DrawAdUnlockBadgeRow(economy, adMob, audio, "concierge:protocol", "Protocol Escort Car", "Summon an executive security escort", isCityScene ? "SUMMON" : null, cardStyle, subtitleStyle, labelStyle, btnStyle, primaryBtnStyle, () => onConciergeSummon?.Invoke("protocol"));
            DrawAdUnlockBadgeRow(economy, adMob, audio, "concierge:sheru", "Chota Sheru Companion", "Summon your loyal lion companion", isCityScene ? "SUMMON" : null, cardStyle, subtitleStyle, labelStyle, btnStyle, primaryBtnStyle, () => onConciergeSummon?.Invoke("sheru"));
            DrawAdUnlockBadgeRow(economy, adMob, audio, "concierge:heli", "Private Helicopter", "Unlock instant helicopter access in the city", null, cardStyle, subtitleStyle, labelStyle, btnStyle, primaryBtnStyle, null);
            DrawAdUnlockBadgeRow(economy, adMob, audio, "contract:streetrun", "Street Run Contract", "Unlock high-stakes 4-checkpoint street race", null, cardStyle, subtitleStyle, labelStyle, btnStyle, primaryBtnStyle, null);
            DrawAdUnlockBadgeRow(economy, adMob, audio, "contract:airdrop", "Executive Air Drop", "Unlock sky-ring helicopter contract", null, cardStyle, subtitleStyle, labelStyle, btnStyle, primaryBtnStyle, null);

            GUILayout.Space(10);
            GUILayout.Label($"MILESTONE ACHIEVEMENT BADGES ({economy.GetUnlockedBadgeCount()}/{RichLifeEconomy.MilestoneBadges.Length})", subtitleStyle);
            GUILayout.Space(4);

            foreach (var b in RichLifeEconomy.MilestoneBadges)
            {
                bool earned = economy.IsBadgeUnlocked(b.Id);
                GUILayout.BeginHorizontal(cardStyle);
                GUILayout.BeginVertical();
                GUILayout.Label($"{b.Icon}  {b.Title}   [{(earned ? "UNLOCKED" : "LOCKED")}]", subtitleStyle);
                GUILayout.Label($"{b.Description}  |  Bonus: +${b.RewardCash:N0}", labelStyle);
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();
                GUILayout.Label(earned ? "EARNED" : "IN PROGRESS", earned ? primaryBtnStyle : btnStyle, GUILayout.Width(116), GUILayout.Height(36));
                GUILayout.EndHorizontal();
                GUILayout.Space(4);
            }
        }

        private void DrawAdUnlockBadgeRow(
            RichLifeEconomy economy,
            AdMobAdsManager adMob,
            SheruBhaiAudioManager audio,
            string key,
            string title,
            string desc,
            string activeActionLabel,
            GUIStyle cardStyle,
            GUIStyle subtitleStyle,
            GUIStyle labelStyle,
            GUIStyle btnStyle,
            GUIStyle primaryBtnStyle,
            Action onAction)
        {
            bool unlocked = economy.IsFeatureUnlocked(key);
            int watched = economy.GetFeatureAdWatches(key);

            GUILayout.BeginHorizontal(cardStyle);
            GUILayout.BeginVertical();
            string badge = unlocked ? "UNLOCKED" : $"LOCKED {watched}/{RichLifeEconomy.RequiredRewardedWatches}";
            GUILayout.Label($"{title}   [{badge}]", subtitleStyle);
            GUILayout.Label(desc, labelStyle);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();

            if (unlocked)
            {
                if (!string.IsNullOrEmpty(activeActionLabel) && onAction != null)
                {
                    if (GUILayout.Button(activeActionLabel, primaryBtnStyle, GUILayout.Width(120), GUILayout.Height(40)))
                    {
                        audio?.PlayClick();
                        onAction.Invoke();
                    }
                }
                else
                {
                    GUILayout.Label("READY", primaryBtnStyle, GUILayout.Width(120), GUILayout.Height(36));
                }
            }
            else
            {
                if (GUILayout.Button($"WATCH AD\n({watched}/{RichLifeEconomy.RequiredRewardedWatches})", btnStyle, GUILayout.Width(120), GUILayout.Height(40)))
                {
                    audio?.PlayClick();
                    adMob?.ShowRewardedForFeature(key, title, onAction);
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(4);
        }

        private void DrawSettingsTab(
            RichLifeEconomy economy,
            RichLifeRateManager rateManager,
            AdMobAdsManager adMob,
            SheruBhaiAudioManager audio,
            SheruBhaiTouchInput touch,
            GUIStyle cardStyle,
            GUIStyle subtitleStyle,
            GUIStyle labelStyle,
            GUIStyle btnStyle,
            GUIStyle primaryBtnStyle,
            Action onGoToGarage)
        {
            GUILayout.BeginVertical(cardStyle);
            GUILayout.Label("TYCOON PROFILE", subtitleStyle);
            GUILayout.Label($"Rank: {economy.GetTycoonRank()}   •   Day {economy.Data.Day}", labelStyle);
            GUILayout.Label($"Cash: ${economy.Data.Cash:N0}   •   Net Worth: ${economy.GetNetWorth():N0}", labelStyle);
            GUILayout.Label($"Owned Vehicles: {economy.Data.OwnedVehicles.Count}   •   Contracts: {economy.Data.ContractsCompleted} (Streak: {economy.Data.ContractStreak})", labelStyle);
            GUILayout.Label($"Top Speed: {economy.Data.BestSpeedKmh} km/h   •   Badges: {economy.GetUnlockedBadgeCount()}/{RichLifeEconomy.MilestoneBadges.Length}", labelStyle);
            GUILayout.EndVertical();

            GUILayout.Space(8);

            GUILayout.BeginVertical(cardStyle);
            GUILayout.Label("CITY LIGHTING & ATMOSPHERE", subtitleStyle);
            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < RichLifeAtmosphere.ModeLabels.Length; i++)
            {
                bool active = economy.Data.TimeOfDayMode == i;
                if (GUILayout.Button(RichLifeAtmosphere.ModeLabels[i], active ? primaryBtnStyle : btnStyle, GUILayout.Height(34)))
                {
                    audio?.PlayClick();
                    economy.Data.TimeOfDayMode = i;
                    economy.Save();
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            GUILayout.Space(8);

            GUILayout.BeginVertical(cardStyle);
            GUILayout.Label("AUDIO, PRIVACY & SUPPORT", subtitleStyle);
            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(SheruBhaiGameState.MusicMuted ? "Music: OFF" : "Music: ON", btnStyle, GUILayout.Height(36)))
                audio?.ToggleMusicMute();
            if (adMob != null && GUILayout.Button("Ad Privacy / Consent", btnStyle, GUILayout.Height(36)))
            {
                audio?.PlayClick();
                adMob.RequestConsentPrivacyForm();
            }
            if (!Application.isMobilePlatform && touch != null)
            {
                if (GUILayout.Button(touch.EnabledOnDesktopPreview ? "Touch UI: ON" : "Touch UI: OFF", btnStyle, GUILayout.Height(36)))
                    touch.EnabledOnDesktopPreview = !touch.EnabledOnDesktopPreview;
            }
            if (GUILayout.Button("Visit Garage", btnStyle, GUILayout.Height(36)))
            {
                IsOpen = false;
                onGoToGarage?.Invoke();
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            if (rateManager != null && GUILayout.Button("Rate on App Store", primaryBtnStyle, GUILayout.Height(36), GUILayout.Width(190)))
            {
                audio?.PlayClick();
                rateManager.OpenAppStoreReviewPage();
            }
            GUILayout.Space(8);
            if (GUILayout.Button("Reset Save Data", btnStyle, GUILayout.Height(36), GUILayout.Width(150)))
            {
                audio?.PlayClick();
                economy.ResetProgress();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }
    }
}
