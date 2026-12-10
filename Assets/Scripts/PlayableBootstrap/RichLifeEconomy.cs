using System;
using System.Collections.Generic;
using UnityEngine;

namespace SheruBhai.Bootstrap
{
    [Serializable]
    public sealed class BusinessDef
    {
        public string Id;
        public string Name;
        public string Tagline;
        public int BaseCost;
        public int BaseIncomePerCycle;
        public int MaxLevel = 5;
    }

    [Serializable]
    public sealed class PaintFinish
    {
        public string Name;
        public Color Color;
        public int Price;
    }

    [Serializable]
    public sealed class RichLifeSaveData
    {
        public long Cash = 15000;
        public long TotalEarned = 15000;
        public int Day = 1;
        public int ContractsCompleted = 0;
        public int BestSpeedKmh = 0;
        public int TimeOfDayMode = 0; // 0=Auto, 1=Morning, 2=GoldenHour, 3=Night
        public string SelectedVehicle = "1)Audi Rs6_Low";
        public List<string> OwnedVehicles = new List<string>();
        public List<string> BusinessIds = new List<string>();
        public List<int> BusinessLevels = new List<int>();
        public List<string> PaintVehicleNames = new List<string>();
        public List<int> PaintIndices = new List<int>();
        public List<string> AdUnlockKeys = new List<string>();
        public List<int> AdUnlockCounts = new List<int>();
        public List<string> UnlockedBadges = new List<string>();
        public int ContractStreak = 0;
    }

    public sealed class BadgeDef
    {
        public string Id;
        public string Title;
        public string Description;
        public string Icon;
        public long RewardCash;
    }

    public struct VehicleStats
    {
        public string Tier;
        public int Speed;     // 0-100
        public int Handling;  // 0-100
        public int Prestige;  // 0-100
    }

    /// <summary>
    /// Persistent Rich Life Sim economy: wealth, Tycoon ranks, passive business empire,
    /// vehicle ownership, paint customization, and live toast notifications.
    /// </summary>
    public sealed class RichLifeEconomy : MonoBehaviour
    {
        private const string SaveKey = "SheruBhai.RichLifeSim.Save.v1";
        private const float PassiveIncomeInterval = 25f;
        public const int RequiredRewardedWatches = 3;

        public static readonly BusinessDef[] Businesses =
        {
            new BusinessDef { Id = "espresso", Name = "Espresso Lounge", Tagline = "Artisan cafe in downtown", BaseCost = 5000, BaseIncomePerCycle = 750 },
            new BusinessDef { Id = "detailing", Name = "Exotic Auto Spa", Tagline = "Ceramic detailing for supercars", BaseCost = 18000, BaseIncomePerCycle = 2600 },
            new BusinessDef { Id = "club", Name = "Skyline Lounge", Tagline = "VIP rooftop hospitality venue", BaseCost = 48000, BaseIncomePerCycle = 6800 },
            new BusinessDef { Id = "yacht", Name = "Marina Yacht Club", Tagline = "Private coastal yacht charters", BaseCost = 115000, BaseIncomePerCycle = 16500 },
            new BusinessDef { Id = "ventures", Name = "Lion Venture Fund", Tagline = "High-growth tech investments", BaseCost = 260000, BaseIncomePerCycle = 38000 },
            new BusinessDef { Id = "tower", Name = "Golden Lion Tower", Tagline = "Signature luxury skyscraper", BaseCost = 600000, BaseIncomePerCycle = 92000 }
        };

        public static readonly PaintFinish[] PaintFinishes =
        {
            new PaintFinish { Name = "Factory", Color = Color.white, Price = 0 },
            new PaintFinish { Name = "Royal Gold", Color = new Color(0.95f, 0.74f, 0.18f), Price = 2500 },
            new PaintFinish { Name = "Crimson", Color = new Color(0.84f, 0.10f, 0.14f), Price = 2000 },
            new PaintFinish { Name = "Obsidian", Color = new Color(0.10f, 0.11f, 0.13f), Price = 2000 },
            new PaintFinish { Name = "Pearl White", Color = new Color(0.94f, 0.95f, 0.97f), Price = 1500 },
            new PaintFinish { Name = "Emerald", Color = new Color(0.08f, 0.56f, 0.34f), Price = 2500 },
            new PaintFinish { Name = "Sapphire", Color = new Color(0.10f, 0.34f, 0.85f), Price = 2500 },
            new PaintFinish { Name = "Sunset", Color = new Color(0.96f, 0.42f, 0.10f), Price = 3000 }
        };

        public RichLifeSaveData Data { get; private set; }
        public string ActiveToast { get; private set; }
        public float ToastTimer { get; private set; }
        public float PassiveProgress => Mathf.Clamp01(_incomeTimer / PassiveIncomeInterval);

        private float _incomeTimer;
        private float _dayTimer;
        private string _lastRank;
        private SheruBhaiAudioManager _audio;
        private RichLifeRateManager _rateManager;

        public static readonly BadgeDef[] MilestoneBadges =
        {
            new BadgeDef { Id = "badge:first_ride", Title = "Fleet Collector", Description = "Own 2 or more luxury rides", Icon = "[FLEET]", RewardCash = 5000 },
            new BadgeDef { Id = "badge:speed_demon", Title = "Speed Demon", Description = "Hit 180+ km/h in the city", Icon = "[SPEED]", RewardCash = 8000 },
            new BadgeDef { Id = "badge:empire_founder", Title = "Empire Founder", Description = "Acquire your first business", Icon = "[BIZ]", RewardCash = 6000 },
            new BadgeDef { Id = "badge:mogul", Title = "City Mogul", Description = "Own 4+ businesses simultaneously", Icon = "[MOGUL]", RewardCash = 20000 },
            new BadgeDef { Id = "badge:contract_pro", Title = "Contract Pro", Description = "Complete 3 Rich Life contracts", Icon = "[PRO]", RewardCash = 10000 },
            new BadgeDef { Id = "badge:ad_supporter", Title = "Sponsor Badge", Description = "Unlock any item via Rewarded Ads", Icon = "[VIP]", RewardCash = 7500 },
            new BadgeDef { Id = "badge:paint_artist", Title = "Custom Studio", Description = "Apply a custom metallic finish", Icon = "[PAINT]", RewardCash = 3000 }
        };

        public void Initialize(SheruBhaiAudioManager audio, RichLifeRateManager rateManager = null)
        {
            _audio = audio;
            _rateManager = rateManager;
            Load();
            _lastRank = GetTycoonRank();
            EvaluateBadges(silent: true);
        }

        public void Load()
        {
            string raw = PlayerPrefs.GetString(SaveKey, "");
            if (!string.IsNullOrEmpty(raw))
            {
                try
                {
                    Data = JsonUtility.FromJson<RichLifeSaveData>(raw);
                }
                catch
                {
                    Data = null;
                }
            }

            if (Data == null)
            {
                Data = new RichLifeSaveData();
            }

            // Ensure starter cars are always owned
            EnsureOwned("1)Audi Rs6_Low");
            EnsureOwned("7)Lada_2107_Low");
            EnsureOwned("14)Vaz_Azelow_Low");
            if (string.IsNullOrEmpty(Data.SelectedVehicle)) Data.SelectedVehicle = "1)Audi Rs6_Low";
            SheruBhaiGameState.SelectedVehicleName = Data.SelectedVehicle;
            Save();
        }

        public void Save()
        {
            if (Data == null) return;
            Data.SelectedVehicle = SheruBhaiGameState.SelectedVehicleName;
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(Data));
            PlayerPrefs.Save();
        }

        public void ResetProgress()
        {
            PlayerPrefs.DeleteKey(SaveKey);
            Data = new RichLifeSaveData();
            EnsureOwned("1)Audi Rs6_Low");
            EnsureOwned("7)Lada_2107_Low");
            EnsureOwned("14)Vaz_Azelow_Low");
            SheruBhaiGameState.SelectedVehicleName = Data.SelectedVehicle;
            Save();
            _lastRank = GetTycoonRank();
            PushToast("Progress reset — Welcome back, Sheru Bhai!");
        }

        public void Tick()
        {
            if (Data == null) return;

            if (ToastTimer > 0f)
            {
                ToastTimer -= Time.deltaTime;
                if (ToastTimer <= 0f) ActiveToast = "";
            }

            // Advance in-game day every 150 seconds
            _dayTimer += Time.deltaTime;
            if (_dayTimer >= 150f)
            {
                _dayTimer = 0f;
                Data.Day++;
                Save();
                PushToast($"Day {Data.Day} — Your empire awaits!");
            }

            // Passive empire payout cycle
            int income = GetTotalPassiveIncome();
            if (income > 0)
            {
                _incomeTimer += Time.deltaTime;
                if (_incomeTimer >= PassiveIncomeInterval)
                {
                    _incomeTimer = 0f;
                    AddCash(income, $"Empire Payout: +${income:N0}");
                }
            }
            else
            {
                _incomeTimer = 0f;
            }
        }

        public void PushToast(string message, float duration = 3.6f)
        {
            ActiveToast = message;
            ToastTimer = duration;
        }

        public void AddCash(long amount, string reason = null)
        {
            if (amount <= 0) return;
            Data.Cash += amount;
            Data.TotalEarned += amount;
            Save();

            if (!string.IsNullOrEmpty(reason))
            {
                PushToast(reason);
            }

            string newRank = GetTycoonRank();
            if (newRank != _lastRank)
            {
                _lastRank = newRank;
                _audio?.PlayComplete();
                PushToast($"RANK UP! You are now: {newRank}", 4.5f);
            }
        }

        public bool SpendCash(long amount)
        {
            if (amount <= 0) return true;
            if (Data.Cash < amount) return false;
            Data.Cash -= amount;
            Save();
            return true;
        }

        public void RecordContractComplete(long reward, string contractTitle)
        {
            Data.ContractsCompleted++;
            Data.ContractStreak = Mathf.Min(5, Data.ContractStreak + 1);
            float streakMult = 1f + (Data.ContractStreak - 1) * 0.10f;
            long finalReward = Mathf.RoundToInt(reward * streakMult);
            _audio?.PlayComplete();
            string streakLabel = Data.ContractStreak > 1 ? $" ({Data.ContractStreak}x Streak!)" : "";
            AddCash(finalReward, $"{contractTitle} Complete!{streakLabel} +${finalReward:N0}");
            EvaluateBadges();
            _rateManager?.NotifyPositiveMilestone(Data.ContractsCompleted, GetOwnedBusinessCount());
        }

        public int GetOwnedBusinessCount()
        {
            int count = 0;
            foreach (var b in Businesses)
            {
                if (GetBusinessLevel(b.Id) > 0) count++;
            }
            return count;
        }

        public void RecordSpeed(float kmh)
        {
            int rounded = Mathf.RoundToInt(kmh);
            if (rounded > Data.BestSpeedKmh && rounded >= 80)
            {
                Data.BestSpeedKmh = rounded;
                Save();
                EvaluateBadges();
            }
        }

        public int GetBusinessLevel(string id)
        {
            int idx = Data.BusinessIds.IndexOf(id);
            return idx >= 0 && idx < Data.BusinessLevels.Count ? Data.BusinessLevels[idx] : 0;
        }

        public int GetNextBusinessCost(BusinessDef def)
        {
            int lvl = GetBusinessLevel(def.Id);
            return Mathf.RoundToInt(def.BaseCost * Mathf.Pow(1.75f, lvl));
        }

        public int GetBusinessIncome(BusinessDef def)
        {
            int lvl = GetBusinessLevel(def.Id);
            if (lvl <= 0) return 0;
            return def.BaseIncomePerCycle * lvl;
        }

        public int GetTotalPassiveIncome()
        {
            int total = 0;
            foreach (var b in Businesses) total += GetBusinessIncome(b);
            return total;
        }

        public bool TryUpgradeBusiness(BusinessDef def)
        {
            int lvl = GetBusinessLevel(def.Id);
            if (lvl >= def.MaxLevel) return false;
            int cost = GetNextBusinessCost(def);
            if (!SpendCash(cost)) return false;

            int idx = Data.BusinessIds.IndexOf(def.Id);
            if (idx < 0)
            {
                Data.BusinessIds.Add(def.Id);
                Data.BusinessLevels.Add(1);
            }
            else
            {
                Data.BusinessLevels[idx] = lvl + 1;
            }
            Save();
            _audio?.PlayComplete();
            PushToast(lvl == 0
                ? $"Acquired {def.Name}! (+${def.BaseIncomePerCycle:N0}/25s)"
                : $"{def.Name} upgraded to Lv.{lvl + 1}!");
            EvaluateBadges();
            _rateManager?.NotifyPositiveMilestone(Data.ContractsCompleted, GetOwnedBusinessCount());
            return true;
        }

        public static int GetVehiclePrice(string rawName)
        {
            string n = rawName.ToLowerInvariant();
            if (n.Contains("lada") || n.Contains("vaz")) return 0;
            if (n.Contains("rs6")) return 0; // Starter executive ride
            if (n.Contains("scooter")) return 16000;
            if (n.Contains("ninja") || n.Contains("kawasaki") || n.Contains("kawasaiki")) return 48000;
            if (n.Contains("cruiser") || n.Contains("bike") || n.Contains("harley") || n.Contains("cbr") || n.Contains("yamaha")) return 32000;
            if (n.Contains("rs7")) return 28000;
            if (n.Contains("bmw m5")) return 35000;
            if (n.Contains("x6")) return 45000;
            if (n.Contains("bmw_gt")) return 60000;
            if (n.Contains("cls")) return 55000;
            if (n.Contains("e_63")) return 72000;
            if (n.Contains("lexus")) return 85000;
            if (n.Contains("maybach")) return 135000;
            if (n.Contains("gtr")) return 165000;
            if (n.Contains("urus") || n.Contains("lamborghini")) return 220000;
            if (n.Contains("ferrari")) return 280000;
            return 40000;
        }

        public bool IsVehicleOwned(string rawName) => Data.OwnedVehicles.Contains(rawName) || IsFeatureUnlocked($"veh:{rawName}");

        public int GetFeatureAdWatches(string featureKey)
        {
            if (Data == null || Data.AdUnlockKeys == null) return 0;
            int idx = Data.AdUnlockKeys.IndexOf(featureKey);
            return idx >= 0 && idx < Data.AdUnlockCounts.Count ? Data.AdUnlockCounts[idx] : 0;
        }

        public bool IsFeatureUnlocked(string featureKey)
        {
            if (featureKey == "scene:city") return true; // Core Open-World City gameplay is always unlocked free
            return GetFeatureAdWatches(featureKey) >= RequiredRewardedWatches;
        }

        public static VehicleStats GetVehicleStats(string rawName)
        {
            string n = rawName.ToLowerInvariant();
            if (n.Contains("ferrari")) return new VehicleStats { Tier = "HYPER", Speed = 98, Handling = 92, Prestige = 99 };
            if (n.Contains("urus") || n.Contains("lamborghini")) return new VehicleStats { Tier = "SUPER", Speed = 94, Handling = 88, Prestige = 96 };
            if (n.Contains("gtr")) return new VehicleStats { Tier = "SUPER", Speed = 95, Handling = 90, Prestige = 92 };
            if (n.Contains("maybach")) return new VehicleStats { Tier = "EXECUTIVE", Speed = 82, Handling = 84, Prestige = 98 };
            if (n.Contains("lexus") || n.Contains("e_63") || n.Contains("cls")) return new VehicleStats { Tier = "SPORT", Speed = 86, Handling = 85, Prestige = 86 };
            if (n.Contains("bmw_gt") || n.Contains("x6") || n.Contains("bmw m5") || n.Contains("rs7")) return new VehicleStats { Tier = "SPORT", Speed = 84, Handling = 82, Prestige = 82 };
            if (n.Contains("ninja") || n.Contains("kawasaki") || n.Contains("kawasaiki")) return new VehicleStats { Tier = "SUPERBIKE", Speed = 96, Handling = 95, Prestige = 91 };
            if (n.Contains("cruiser") || n.Contains("bike") || n.Contains("harley") || n.Contains("cbr") || n.Contains("yamaha")) return new VehicleStats { Tier = "TWO-WHEEL", Speed = 88, Handling = 94, Prestige = 80 };
            if (n.Contains("scooter")) return new VehicleStats { Tier = "STREET", Speed = 64, Handling = 92, Prestige = 55 };
            if (n.Contains("rs6")) return new VehicleStats { Tier = "STARTER", Speed = 78, Handling = 80, Prestige = 74 };
            return new VehicleStats { Tier = "STREET", Speed = 72, Handling = 76, Prestige = 68 };
        }

        public bool IsBadgeUnlocked(string badgeId)
        {
            return Data != null && Data.UnlockedBadges != null && Data.UnlockedBadges.Contains(badgeId);
        }

        public int GetUnlockedBadgeCount()
        {
            return Data?.UnlockedBadges?.Count ?? 0;
        }

        public int GetTotalAdUnlocksCompleted()
        {
            if (Data == null || Data.AdUnlockCounts == null) return 0;
            int total = 0;
            foreach (int c in Data.AdUnlockCounts)
            {
                if (c >= RequiredRewardedWatches) total++;
            }
            return total;
        }

        public void EvaluateBadges(bool silent = false)
        {
            if (Data == null) return;
            if (Data.UnlockedBadges == null) Data.UnlockedBadges = new List<string>();

            TryGrantBadge("badge:first_ride", Data.OwnedVehicles.Count >= 2, silent);
            TryGrantBadge("badge:speed_demon", Data.BestSpeedKmh >= 180, silent);
            TryGrantBadge("badge:empire_founder", GetOwnedBusinessCount() >= 1, silent);
            TryGrantBadge("badge:mogul", GetOwnedBusinessCount() >= 4, silent);
            TryGrantBadge("badge:contract_pro", Data.ContractsCompleted >= 3, silent);
            TryGrantBadge("badge:ad_supporter", GetTotalAdUnlocksCompleted() >= 1, silent);

            bool hasCustomPaint = false;
            if (Data.PaintIndices != null)
            {
                foreach (int pi in Data.PaintIndices)
                {
                    if (pi > 0) { hasCustomPaint = true; break; }
                }
            }
            TryGrantBadge("badge:paint_artist", hasCustomPaint, silent);
        }

        private void TryGrantBadge(string id, bool condition, bool silent)
        {
            if (!condition || Data.UnlockedBadges.Contains(id)) return;
            Data.UnlockedBadges.Add(id);

            BadgeDef def = null;
            foreach (var b in MilestoneBadges)
            {
                if (b.Id == id) { def = b; break; }
            }

            if (def != null && def.RewardCash > 0)
            {
                Data.Cash += def.RewardCash;
                Data.TotalEarned += def.RewardCash;
            }
            Save();

            if (!silent && def != null)
            {
                _audio?.PlayComplete();
                PushToast($"BADGE UNLOCKED: {def.Title}! +${def.RewardCash:N0}", 4.5f);
            }
        }

        public int RecordFeatureAdWatch(string featureKey, string displayName)
        {
            if (Data.AdUnlockKeys == null) Data.AdUnlockKeys = new List<string>();
            if (Data.AdUnlockCounts == null) Data.AdUnlockCounts = new List<int>();

            int idx = Data.AdUnlockKeys.IndexOf(featureKey);
            int nextCount;
            if (idx < 0)
            {
                nextCount = 1;
                Data.AdUnlockKeys.Add(featureKey);
                Data.AdUnlockCounts.Add(nextCount);
            }
            else
            {
                nextCount = Mathf.Min(RequiredRewardedWatches, Data.AdUnlockCounts[idx] + 1);
                Data.AdUnlockCounts[idx] = nextCount;
            }

            if (nextCount >= RequiredRewardedWatches)
            {
                if (featureKey.StartsWith("veh:"))
                {
                    EnsureOwned(featureKey.Substring(4));
                }
                _audio?.PlayComplete();
                PushToast($"UNLOCKED! {displayName} is now yours!", 4.2f);
            }
            else
            {
                _audio?.PlayCheckpoint();
                PushToast($"{displayName}: {nextCount}/{RequiredRewardedWatches} ads watched!");
            }

            Save();
            EvaluateBadges();
            return nextCount;
        }

        private void EnsureOwned(string rawName)
        {
            if (!Data.OwnedVehicles.Contains(rawName)) Data.OwnedVehicles.Add(rawName);
        }

        public bool TryBuyVehicle(string rawName)
        {
            if (IsVehicleOwned(rawName)) return true;
            int price = GetVehiclePrice(rawName);
            if (!SpendCash(price)) return false;
            EnsureOwned(rawName);
            Save();
            _audio?.PlayComplete();
            PushToast($"Purchased {SheruBhaiGameState.FormatVehicleDisplayName(rawName)}!");
            EvaluateBadges();
            return true;
        }

        public int GetVehiclePaintIndex(string rawName)
        {
            int idx = Data.PaintVehicleNames.IndexOf(rawName);
            if (idx >= 0 && idx < Data.PaintIndices.Count)
            {
                return Mathf.Clamp(Data.PaintIndices[idx], 0, PaintFinishes.Length - 1);
            }
            return 0;
        }

        public bool TrySetVehiclePaint(string rawName, int paintIndex)
        {
            paintIndex = Mathf.Clamp(paintIndex, 0, PaintFinishes.Length - 1);
            int current = GetVehiclePaintIndex(rawName);
            if (current == paintIndex) return true;

            int price = PaintFinishes[paintIndex].Price;
            if (price > 0 && !SpendCash(price)) return false;

            int idx = Data.PaintVehicleNames.IndexOf(rawName);
            if (idx < 0)
            {
                Data.PaintVehicleNames.Add(rawName);
                Data.PaintIndices.Add(paintIndex);
            }
            else
            {
                Data.PaintIndices[idx] = paintIndex;
            }
            Save();
            _audio?.PlayPopup();
            PushToast($"Applied {PaintFinishes[paintIndex].Name} finish!");
            EvaluateBadges();
            return true;
        }

        public long GetNetWorth()
        {
            long worth = Data.Cash;
            foreach (var v in Data.OwnedVehicles) worth += GetVehiclePrice(v);
            foreach (var b in Businesses)
            {
                int lvl = GetBusinessLevel(b.Id);
                for (int i = 0; i < lvl; i++)
                {
                    worth += Mathf.RoundToInt(b.BaseCost * Mathf.Pow(1.75f, i));
                }
            }
            return worth;
        }

        public string GetTycoonRank()
        {
            long nw = GetNetWorth();
            if (nw >= 3000000) return "Billionaire Lion";
            if (nw >= 1000000) return "High Roller Mogul";
            if (nw >= 350000) return "City Tycoon";
            if (nw >= 100000) return "Luxury Collector";
            if (nw >= 35000) return "Rising Entrepreneur";
            return "Street Hustler";
        }
    }
}
