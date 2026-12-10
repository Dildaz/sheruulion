using System.Collections.Generic;
using UnityEngine;

namespace SheruBhai.Bootstrap
{
    public enum ContractType
    {
        None,
        VipDelivery,
        StreetRun,
        PropertyTour,
        ExecutiveAirDrop
    }

    /// <summary>
    /// Open-world Rich Life contract & checkpoint system with 3D glowing sky-pillar
    /// waypoints, compass bearing, timers, and cash rewards anchored to real city streets.
    /// </summary>
    public sealed class RichLifeMissions : MonoBehaviour
    {
        private RichLifeEconomy _economy;
        private SheruBhaiAudioManager _audio;
        private AdMobAdsManager _adMob;
        private readonly List<Vector3> _cityAnchors = new List<Vector3>();

        private ContractType _activeType = ContractType.None;
        private string _activeTitle = "";
        private long _activeReward;
        private float _timeRemaining;
        private bool _hasTimer;
        private readonly List<Vector3> _waypoints = new List<Vector3>();
        private int _waypointIndex;
        private float _captureRadius = 9f;

        private GameObject _beaconRoot;
        private Transform _beaconRing;

        public bool HasActiveContract => _activeType != ContractType.None;
        public string ActiveTitle => _activeTitle;
        public long ActiveReward => _activeReward;
        public float TimeRemaining => _timeRemaining;
        public bool HasTimer => _hasTimer;
        public int CurrentStep => _waypointIndex + 1;
        public int TotalSteps => _waypoints.Count;
        public Vector3 CurrentTarget => _waypointIndex < _waypoints.Count ? _waypoints[_waypointIndex] : Vector3.zero;

        public void Initialize(RichLifeEconomy economy, SheruBhaiAudioManager audio, Vector3 playerOrigin, AdMobAdsManager adMob = null)
        {
            _economy = economy;
            _audio = audio;
            _adMob = adMob;
            DiscoverCityAnchors(playerOrigin);
        }

        private void OnDestroy()
        {
            DestroyBeacon();
        }

        private void DiscoverCityAnchors(Vector3 origin)
        {
            _cityAnchors.Clear();

            // Gather real street/spawn anchors already placed across the city map
            foreach (var t in FindObjectsOfType<Transform>())
            {
                if (t == null) continue;
                string n = t.name;
                if (n == "PlayerStartPosition" || n.EndsWith("_EnemySpawnPoint (1)"))
                {
                    Vector3 p = t.position;
                    if (Vector3.Distance(p, origin) > 60f && Vector3.Distance(p, origin) < 1600f)
                    {
                        AddUniqueAnchor(p);
                    }
                }
            }

            // Fallback procedural street ring anchors around the player if few markers exist
            if (_cityAnchors.Count < 6)
            {
                float[] angles = { 25f, 80f, 140f, 200f, 260f, 320f };
                float[] radii = { 110f, 180f, 240f, 160f, 210f, 130f };
                for (int i = 0; i < angles.Length; i++)
                {
                    float rad = angles[i] * Mathf.Deg2Rad;
                    Vector3 guess = origin + new Vector3(Mathf.Cos(rad) * radii[i], 0f, Mathf.Sin(rad) * radii[i]);
                    if (Physics.Raycast(guess + Vector3.up * 40f, Vector3.down, out RaycastHit hit, 120f))
                    {
                        guess = hit.point;
                    }
                    AddUniqueAnchor(guess);
                }
            }
        }

        private void AddUniqueAnchor(Vector3 pos)
        {
            foreach (var existing in _cityAnchors)
            {
                if (Vector3.Distance(existing, pos) < 55f) return;
            }
            _cityAnchors.Add(pos);
        }

        public void StartContract(ContractType type, Vector3 currentPos)
        {
            CancelContract(silent: true);
            _waypoints.Clear();
            _waypointIndex = 0;

            var sorted = new List<Vector3>(_cityAnchors);
            sorted.Sort((a, b) => Vector3.Distance(currentPos, a).CompareTo(Vector3.Distance(currentPos, b)));

            if (sorted.Count == 0)
            {
                sorted.Add(currentPos + new Vector3(120f, 0f, 80f));
                sorted.Add(currentPos + new Vector3(-140f, 0f, 160f));
                sorted.Add(currentPos + new Vector3(80f, 0f, -180f));
            }

            _activeType = type;
            switch (type)
            {
                case ContractType.VipDelivery:
                    _activeTitle = "VIP Luxury Delivery";
                    _activeReward = 18000;
                    _hasTimer = true;
                    _timeRemaining = 95f;
                    _captureRadius = 10f;
                    // Pick a mid-to-far landmark
                    int pickIdx = Mathf.Min(sorted.Count - 1, Mathf.Max(0, Random.Range(sorted.Count / 3, Mathf.Min(sorted.Count, 6))));
                    _waypoints.Add(SnapToGround(sorted[pickIdx]));
                    break;

                case ContractType.StreetRun:
                    _activeTitle = "City Street Run";
                    _activeReward = 28000;
                    _hasTimer = true;
                    _timeRemaining = 120f;
                    _captureRadius = 11f;
                    int count = Mathf.Min(4, sorted.Count);
                    for (int i = 0; i < count; i++) _waypoints.Add(SnapToGround(sorted[i]));
                    break;

                case ContractType.PropertyTour:
                    _activeTitle = "Real Estate Tour";
                    _activeReward = 22000;
                    _hasTimer = false;
                    _timeRemaining = 0f;
                    _captureRadius = 10f;
                    int pCount = Mathf.Min(3, sorted.Count);
                    for (int i = 0; i < pCount; i++)
                    {
                        int idx = (i * 2) % sorted.Count;
                        _waypoints.Add(SnapToGround(sorted[idx]));
                    }
                    break;

                case ContractType.ExecutiveAirDrop:
                    _activeTitle = "Executive Air Drop";
                    _activeReward = 35000;
                    _hasTimer = true;
                    _timeRemaining = 135f;
                    _captureRadius = 18f;
                    int aCount = Mathf.Min(3, sorted.Count);
                    for (int i = 0; i < aCount; i++)
                    {
                        Vector3 sky = SnapToGround(sorted[i]) + Vector3.up * (32f + i * 8f);
                        _waypoints.Add(sky);
                    }
                    break;
            }

            SpawnOrMoveBeacon();
            _audio?.PlayPopup();
            _economy?.PushToast($"Contract Started: {_activeTitle} (${_activeReward:N0})");
        }

        public void CancelContract(bool silent = false)
        {
            if (_activeType == ContractType.None) return;
            _activeType = ContractType.None;
            _waypoints.Clear();
            DestroyBeacon();
            if (!silent) _economy?.PushToast("Contract cancelled.");
        }

        public void Tick(Vector3 playerOrVehiclePos)
        {
            if (!HasActiveContract) return;

            if (_beaconRing != null)
            {
                _beaconRing.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
                var lp = _beaconRing.localPosition;
                lp.y = 3.2f + Mathf.Sin(Time.time * 3f) * 0.55f;
                _beaconRing.localPosition = lp;
            }

            if (_hasTimer)
            {
                _timeRemaining -= Time.deltaTime;
                if (_timeRemaining <= 0f)
                {
                    string title = _activeTitle;
                    CancelContract(silent: true);
                    _economy?.PushToast($"Time's up on {title}! Try again.");
                    return;
                }
            }

            float dist = Vector3.Distance(playerOrVehiclePos, CurrentTarget);
            if (dist <= _captureRadius)
            {
                _waypointIndex++;
                if (_waypointIndex >= _waypoints.Count)
                {
                    long bonus = _hasTimer ? Mathf.RoundToInt(_timeRemaining * 75f) : 0;
                    long total = _activeReward + bonus;
                    string title = _activeTitle;
                    CancelContract(silent: true);
                    _economy?.RecordContractComplete(total, title);
                    _adMob?.TryShowInterstitial();
                }
                else
                {
                    _audio?.PlayCheckpoint();
                    SpawnOrMoveBeacon();
                    _economy?.PushToast($"Checkpoint {_waypointIndex}/{_waypoints.Count} reached!");
                }
            }
        }

        public float GetDistanceMeters(Vector3 fromPos)
        {
            return HasActiveContract ? Vector3.Distance(fromPos, CurrentTarget) : 0f;
        }

        public string GetCompassArrow(Transform viewer)
        {
            if (!HasActiveContract || viewer == null) return "";
            Vector3 toTarget = CurrentTarget - viewer.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 0.01f) return "●";
            Vector3 fwd = viewer.forward;
            fwd.y = 0f;
            float angle = Vector3.SignedAngle(fwd.normalized, toTarget.normalized, Vector3.up);
            if (angle < -110f) return "◄◄";
            if (angle < -25f) return "◄";
            if (angle > 110f) return "►►";
            if (angle > 25f) return "►";
            return "▲";
        }

        private static Vector3 SnapToGround(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 35f, Vector3.down, out RaycastHit hit, 120f))
            {
                return hit.point + Vector3.up * 0.2f;
            }
            return p;
        }

        private void SpawnOrMoveBeacon()
        {
            if (_waypoints.Count == 0 || _waypointIndex >= _waypoints.Count) return;

            if (_beaconRoot == null)
            {
                _beaconRoot = new GameObject("[RichLife Waypoint Beacon]");

                Shader sh = Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
                var pillarMat = new Material(sh);
                pillarMat.color = new Color(1f, 0.78f, 0.14f, 0.45f);

                var ringMat = new Material(sh);
                ringMat.color = new Color(1f, 0.90f, 0.25f, 1f);

                var pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pillar.name = "LightPillar";
                Destroy(pillar.GetComponent<Collider>());
                pillar.transform.SetParent(_beaconRoot.transform, false);
                pillar.transform.localScale = new Vector3(1.1f, 55f, 1.1f);
                pillar.transform.localPosition = new Vector3(0f, 55f, 0f);
                pillar.GetComponent<Renderer>().sharedMaterial = pillarMat;

                var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                marker.name = "RotatingDiamond";
                Destroy(marker.GetComponent<Collider>());
                marker.transform.SetParent(_beaconRoot.transform, false);
                marker.transform.localScale = new Vector3(2.2f, 2.2f, 2.2f);
                marker.transform.localPosition = new Vector3(0f, 3.2f, 0f);
                marker.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
                marker.GetComponent<Renderer>().sharedMaterial = ringMat;
                _beaconRing = marker.transform;
            }

            _beaconRoot.transform.position = _waypoints[_waypointIndex];
        }

        private void DestroyBeacon()
        {
            if (_beaconRoot != null)
            {
                Destroy(_beaconRoot);
                _beaconRoot = null;
                _beaconRing = null;
            }
        }
    }
}
