using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SheruBhai.Bootstrap
{
    /// <summary>
    /// Master runtime game manager for "Sheru Bhai Game Real Life Sim".
    /// Orchestrates the 3D Luxury Garage Showroom (with car buying & live metallic paint),
    /// Open-World City (3rd-person animated character, WheelCollider vehicles, Helicopter),
    /// Rich Life Economy & Business Empire, 3D Missions/Beacons, Day-Night Atmosphere,
    /// and responsive iOS Multi-Touch + Desktop controls.
    /// </summary>
    public sealed class SheruBhaiGameManager : MonoBehaviour
    {
        private static SheruBhaiGameManager _instance;

        private SheruBhaiAudioManager _audio;
        private SheruBhaiTouchInput _touch;
        private RichLifeEconomy _economy;
        private RichLifeMissions _missions;
        private RichLifeAtmosphere _atmosphere;
        private RichLifeRateManager _rateManager;
        private AdMobAdsManager _adMob;
        private RichLifeVipLuxurySpawner _vipSpawner;
        private RichLifePhoneUI _phoneUi;
        private int _garageFilter; // 0=All, 1=Cars, 2=Bikes, 3=Owned
        private SheruBhaiGarageController _garage;
        private SheruBhaiThirdPersonPlayer _player;
        private SheruBhaiVehicleController _vehicleCtrl;
        private Camera _cam;

        private bool _isGarageScene;
        private bool _isCityScene;
        private bool _isLoadingScene;
        private float _loadProgress;
        private string _loadingLabel = "";
        private bool _cursorLocked;
        private bool _showControls = true;

        private readonly List<Transform> _cityVehicles = new List<Transform>();
        private Transform _garageSelectedCityCar;
        private Transform _playerBike;
        private Transform _playerHelicopter;
        private Transform _nearestVehicle;
        private float _nearestVehicleDist = float.MaxValue;
        private Vector2 _garageListScroll;

        // Cached Luxury Obsidian & Gold HUD styles
        private bool _stylesReady;
        private Texture2D _panelTex;
        private Texture2D _cardTex;
        private Texture2D _accentTex;
        private Texture2D _accentHoverTex;
        private Texture2D _btnTex;
        private Texture2D _btnHoverTex;
        private Texture2D _barBgTex;
        private Texture2D _toastTex;

        private GUIStyle _panelStyle;
        private GUIStyle _cardStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _subtitleStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _promptStyle;
        private GUIStyle _toastStyle;
        private GUIStyle _compassStyle;
        private GUIStyle _speedStyle;
        private GUIStyle _speedUnitStyle;
        private GUIStyle _btnStyle;
        private GUIStyle _primaryBtnStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (_instance != null) return;
            var host = new GameObject("[SheruBhai Rich Life Manager]");
            DontDestroyOnLoad(host);
            _instance = host.AddComponent<SheruBhaiGameManager>();
        }

        private void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            _audio = gameObject.AddComponent<SheruBhaiAudioManager>();
            _touch = gameObject.AddComponent<SheruBhaiTouchInput>();
            SheruBhaiGameState.TouchInput = _touch;

            _rateManager = gameObject.AddComponent<RichLifeRateManager>();

            _economy = gameObject.AddComponent<RichLifeEconomy>();
            _economy.Initialize(_audio, _rateManager);

            _adMob = gameObject.AddComponent<AdMobAdsManager>();
            _adMob.Initialize(gameObject.name, _economy);

            _vipSpawner = gameObject.AddComponent<RichLifeVipLuxurySpawner>();
            _missions = gameObject.AddComponent<RichLifeMissions>();
            _atmosphere = gameObject.AddComponent<RichLifeAtmosphere>();
            _vehicleCtrl = gameObject.AddComponent<SheruBhaiVehicleController>();
            _phoneUi = new RichLifePhoneUI();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            SetupActiveScene(SceneManager.GetActiveScene());
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            SetupActiveScene(scene);
        }

        private void SetupActiveScene(Scene scene)
        {
            _cursorLocked = false;
            ApplyCursorState();
            _phoneUi.IsOpen = false;
            _vipSpawner.ClearAll();

            if (_vehicleCtrl.ActiveVehicle != null) _vehicleCtrl.ExitVehicle();
            _audio.UpdateVehicleAudio(false, 0f, 0f, false, false);
            _missions.CancelContract(silent: true);

            if (_garage != null) { Destroy(_garage); _garage = null; }
            if (_player != null) { Destroy(_player.gameObject); _player = null; }
            if (_cam != null) { Destroy(_cam.gameObject); _cam = null; }

            _cityVehicles.Clear();
            _garageSelectedCityCar = null;
            _playerBike = null;
            _playerHelicopter = null;
            _nearestVehicle = null;

            string sceneName = scene.name.ToLowerInvariant();
            _isLoadingScene = false;
            _loadProgress = 0f;
            _isGarageScene = sceneName.Contains("garage");
            _isCityScene = !_isGarageScene && (sceneName.Contains("delta") || sceneName.Contains("env") || sceneName.Contains("city"));

            if (!_isGarageScene && !_isCityScene && SceneManager.sceneCountInBuildSettings > 0)
            {
                LoadGarageScene();
                return;
            }

            CreateMasterCamera();
            _vehicleCtrl.Initialize(_cam, _audio);
            _atmosphere.Initialize();

            if (_isGarageScene)
            {
                _garage = gameObject.AddComponent<SheruBhaiGarageController>();
                _garage.Initialize(_cam, _audio, _economy);
            }
            else if (_isCityScene)
            {
                SetupCityScene(scene);
            }
        }

        private void CreateMasterCamera()
        {
            foreach (var existing in FindObjectsOfType<Camera>())
            {
                if (existing != null && existing.targetTexture == null)
                {
                    existing.enabled = false;
                }
            }
            foreach (var al in FindObjectsOfType<AudioListener>())
            {
                if (al != null) al.enabled = false;
            }

            var camGo = new GameObject("[SheruBhai MainCamera]");
            camGo.tag = "MainCamera";
            _cam = camGo.AddComponent<Camera>();
            _cam.nearClipPlane = 0.15f;
            _cam.farClipPlane = 2400f;
            _cam.fieldOfView = 62f;
            camGo.AddComponent<AudioListener>();
        }

        private void SetupCityScene(Scene scene)
        {
            GameObject gangsterChar = null;
            Vector3 spawnPos = new Vector3(285.5f, -4.8f, -1464.6f);
            Quaternion spawnRot = Quaternion.identity;

            foreach (var anim in Resources.FindObjectsOfTypeAll<Animator>())
            {
                if (anim == null || anim.gameObject.scene != scene) continue;
                if (anim.name == "Gangster_Delta" || anim.name.StartsWith("Gangster_Delta"))
                {
                    gangsterChar = anim.gameObject;
                    spawnPos = gangsterChar.transform.position;
                    spawnRot = gangsterChar.transform.rotation;
                    break;
                }
            }

            var playerHost = new GameObject("[SheruBhai Player]");
            playerHost.transform.position = spawnPos;
            playerHost.transform.rotation = spawnRot;
            _player = playerHost.AddComponent<SheruBhaiThirdPersonPlayer>();
            _player.Initialize(_cam, _audio, gangsterChar);
            _player.TeleportTo(spawnPos);

            SpawnGarageSelectedCarNearPlayer(scene, _player.transform.position, _player.transform.forward, _player.transform.right);
            DiscoverCityVehicles(scene);
            _missions.Initialize(_economy, _audio, _player.transform.position, _adMob);
        }

        private void SpawnGarageSelectedCarNearPlayer(Scene scene, Vector3 playerPos, Vector3 forward, Vector3 right)
        {
            string wanted = SheruBhaiGameState.SelectedVehicleName;
            Transform match = null;
            Transform fallbackCar = null;

            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
            {
                if (t == null || t.gameObject.scene != scene) continue;
                if (t.name == wanted)
                {
                    if (t.GetComponentInChildren<WheelCollider>(true) != null)
                    {
                        match = t;
                        break;
                    }
                    if (match == null) match = t;
                }
                else if (fallbackCar == null && Regex.IsMatch(t.name, @"^\d+\)") && t.GetComponentInChildren<WheelCollider>(true) != null)
                {
                    fallbackCar = t;
                }
            }

            Transform chosen = match ?? fallbackCar;
            if (chosen == null) return;

            Transform p = chosen.parent;
            while (p != null)
            {
                if (!p.gameObject.activeSelf) p.gameObject.SetActive(true);
                p = p.parent;
            }
            chosen.gameObject.SetActive(true);

            Vector3 desiredPos = playerPos + right * 4.5f + forward * 5.0f;
            if (Physics.Raycast(desiredPos + Vector3.up * 8f, Vector3.down, out RaycastHit hit, 30f))
            {
                desiredPos = hit.point + Vector3.up * 0.65f;
            }
            chosen.position = desiredPos;
            chosen.rotation = Quaternion.LookRotation(forward, Vector3.up);

            var rb = chosen.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = false;
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            // Apply player's custom metallic paint finish!
            RichLifeCarCustomizer.ApplyPaint(chosen.gameObject, _economy.GetVehiclePaintIndex(chosen.name));
            _garageSelectedCityCar = chosen;
        }

        private void DiscoverCityVehicles(Scene scene)
        {
            _cityVehicles.Clear();
            var seen = new HashSet<Transform>();

            if (_garageSelectedCityCar != null && seen.Add(_garageSelectedCityCar))
            {
                _cityVehicles.Add(_garageSelectedCityCar);
            }

            foreach (var wc in FindObjectsOfType<WheelCollider>())
            {
                var rb = wc.GetComponentInParent<Rigidbody>();
                Transform root = rb != null ? rb.transform : wc.transform.root;
                if (root != null && root.gameObject.activeInHierarchy && seen.Add(root))
                {
                    _cityVehicles.Add(root);
                }
            }

            foreach (var rb in FindObjectsOfType<Rigidbody>())
            {
                if (rb == null || !rb.gameObject.activeInHierarchy) continue;
                string n = rb.name.ToLowerInvariant();
                if (n == "player_bike" || n.Contains("bike"))
                {
                    if (_playerBike == null) _playerBike = rb.transform;
                    if (seen.Add(rb.transform)) _cityVehicles.Add(rb.transform);
                }
                else if (n == "player_helicopter" || n.Contains("heli"))
                {
                    if (_playerHelicopter == null) _playerHelicopter = rb.transform;
                    if (seen.Add(rb.transform)) _cityVehicles.Add(rb.transform);
                }
            }
        }

        private Vector3 GetActiveWorldPosition()
        {
            if (_vehicleCtrl.ActiveVehicle != null) return _vehicleCtrl.ActiveVehicle.position;
            if (_player != null) return _player.transform.position;
            return Vector3.zero;
        }

        private void Update()
        {
            _economy.Tick();

            if (Input.GetKeyDown(KeyCode.P))
            {
                _audio?.PlayClick();
                _phoneUi.IsOpen = !_phoneUi.IsOpen;
                if (_phoneUi.IsOpen && _cursorLocked)
                {
                    _cursorLocked = false;
                    ApplyCursorState();
                }
            }

            if (Input.GetKeyDown(KeyCode.M))
            {
                _audio.ToggleMusicMute();
            }

            if (Input.GetKeyDown(KeyCode.Tab))
            {
                _showControls = !_showControls;
            }

            bool modalOpen = _phoneUi.IsOpen;
            bool inVehicle = _vehicleCtrl.ActiveVehicle != null;
            bool nearVehicle = !inVehicle && _nearestVehicle != null && _nearestVehicleDist <= 7.5f;
            _touch.ConsumeFrameInput(inVehicle, _vehicleCtrl.IsHelicopter, nearVehicle, _isGarageScene || modalOpen);

            // Show AdMob banner cleanly on Garage only when no modal is covering it
            _adMob.SetBannerVisible(_isGarageScene && !modalOpen && !_isLoadingScene);

            if (_isCityScene)
            {
                _atmosphere.Tick(_economy.Data.TimeOfDayMode);
                _missions.Tick(GetActiveWorldPosition());
                if (_player != null && !inVehicle) _vipSpawner.TickCompanionFollow(_player.transform);
                if (inVehicle) _economy.RecordSpeed(_vehicleCtrl.SpeedKmh);
            }

            // Policy-compliant native iOS StoreKit rating check (only when safe & not mid-contract/loading/modal)
            bool safeForRatePrompt = !_isLoadingScene && !modalOpen && !(_isCityScene && _missions.HasActiveContract);
            _rateManager.Tick(safeForRatePrompt, _economy.Data.ContractsCompleted);

            // Pause camera/driving controls while Empire OS is open
            if (modalOpen)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    _phoneUi.IsOpen = false;
                }
                return;
            }

            if (_isGarageScene)
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                {
                    if (_economy.IsFeatureUnlocked("scene:city"))
                    {
                        LoadCityScene();
                    }
                    else
                    {
                        _adMob.ShowRewardedForFeature("scene:city", "Open-World City", LoadCityScene);
                    }
                    return;
                }
                _garage?.Tick();
                return;
            }

            if (!_isCityScene) return;

            if (!Application.isMobilePlatform)
            {
                if (Input.GetKeyDown(KeyCode.L))
                {
                    _cursorLocked = !_cursorLocked;
                    ApplyCursorState();
                }
                else if (Input.GetKeyDown(KeyCode.Escape) && _cursorLocked)
                {
                    _cursorLocked = false;
                    ApplyCursorState();
                }
            }

            if (Input.GetKeyDown(KeyCode.G))
            {
                LoadGarageScene();
                return;
            }

            bool pointerInHud = _showControls && Input.mousePosition.x < 380f * _touch.VirtualScale && Input.mousePosition.y > Screen.height - 220f * _touch.VirtualScale;
            bool lookAllowed = !Application.isMobilePlatform && !_touch.IsTouchUiActive && (_cursorLocked || Input.GetMouseButton(1) || (Input.GetMouseButton(0) && !pointerInHud));

            if (!inVehicle)
            {
                UpdateNearestVehicle();

                if (Input.GetKeyDown(KeyCode.F))
                {
                    _player?.ToggleFlyMode();
                }

                if (Input.GetKeyDown(KeyCode.T) && _garageSelectedCityCar != null && _player != null)
                {
                    _player.TeleportTo(_garageSelectedCityCar.position + _garageSelectedCityCar.right * -3.2f + Vector3.up * 0.5f);
                }
                else if (Input.GetKeyDown(KeyCode.B) && _playerBike != null && _player != null)
                {
                    _player.TeleportTo(_playerBike.position + _playerBike.right * -2.6f + Vector3.up * 0.5f);
                }
                else if (Input.GetKeyDown(KeyCode.H) && _playerHelicopter != null && _player != null)
                {
                    _player.TeleportTo(_playerHelicopter.position + _playerHelicopter.right * -4.2f + Vector3.up * 0.5f);
                }

                if (SheruBhaiGameState.IsEnterExitPressed() && _nearestVehicle != null && _nearestVehicleDist <= 7.5f)
                {
                    _player?.SetVisibleAndActive(false);
                    _vehicleCtrl.EnterVehicle(_nearestVehicle);
                    return;
                }

                _player?.Tick(lookAllowed);
            }
            else
            {
                if (SheruBhaiGameState.IsEnterExitPressed())
                {
                    Vector3 exitPos = _vehicleCtrl.ExitVehicle();
                    if (_player != null)
                    {
                        _player.SetVisibleAndActive(true);
                        _player.TeleportTo(exitPos);
                    }
                    return;
                }

                _vehicleCtrl.TickUpdate(lookAllowed);
            }
        }

        private void FixedUpdate()
        {
            if (_isCityScene && _vehicleCtrl.ActiveVehicle != null && !_phoneUi.IsOpen)
            {
                _vehicleCtrl.TickFixedUpdate();
            }
        }

        private void HandleVipSummon(string kind)
        {
            _audio?.PlayClick();
            string featureKey = $"concierge:{kind}";
            string displayName = kind == "bodyguards" ? "VIP Bodyguard Squad"
                               : (kind == "protocol" ? "VIP Protocol Escort Car" : "Chota Sheru Companion");

            if (!_economy.IsFeatureUnlocked(featureKey))
            {
                _adMob.ShowRewardedForFeature(featureKey, displayName, () => ExecuteVipSummon(kind));
                return;
            }
            ExecuteVipSummon(kind);
        }

        private void ExecuteVipSummon(string kind)
        {
            if (_player == null) return;
            _phoneUi.IsOpen = false;
            if (kind == "bodyguards")
            {
                var bg = _vipSpawner.SummonBodyguards(_player.transform);
                _economy.PushToast(bg != null ? "★ VIP Bodyguard Squad arrived!" : "Bodyguard squad standing by.");
            }
            else if (kind == "protocol")
            {
                var pc = _vipSpawner.SummonProtocolCar(_player.transform);
                if (pc != null)
                {
                    if (!_cityVehicles.Contains(pc.transform)) _cityVehicles.Add(pc.transform);
                    _economy.PushToast("★ VIP Protocol Escort Car parked beside you!");
                }
            }
            else if (kind == "sheru")
            {
                var sb = _vipSpawner.SummonSheruCompanion(_player.transform);
                _economy.PushToast(sb != null ? "★ Chota Sheru joined your side!" : "Chota Sheru ready.");
            }
        }

        // Native iOS Objective-C / Swift UnitySendMessage Receivers (Google AdMob)
        public void OnAdMobInitialized(string msg) => _adMob?.HandleNativeInitialized(msg);
        public void OnAdMobConsentUpdated(string msg) => _adMob?.HandleNativeConsentUpdated(msg);
        public void OnAdMobRewardEarned(string msg) => _adMob?.HandleNativeRewardEarned(msg);
        public void OnAdMobRewardFailed(string msg) => _adMob?.HandleNativeRewardFailed(msg);
        public void OnAdMobNativeLoaded(string msg) => _adMob?.HandleNativeAdLoaded(msg);
        public void OnAdMobNativeFailed(string msg) { }

        private void UpdateNearestVehicle()
        {
            _nearestVehicle = null;
            _nearestVehicleDist = float.MaxValue;
            if (_player == null) return;

            Vector3 p = _player.transform.position;
            for (int i = _cityVehicles.Count - 1; i >= 0; i--)
            {
                var v = _cityVehicles[i];
                if (v == null || !v.gameObject.activeInHierarchy) continue;
                float d = Vector3.Distance(p, v.position);
                if (d < _nearestVehicleDist)
                {
                    _nearestVehicleDist = d;
                    _nearestVehicle = v;
                }
            }
        }

        private void LoadGarageScene()
        {
            if (_isLoadingScene) return;
            _audio?.PlayClick();
            _adMob?.TryShowInterstitial();
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
            {
                string fileName = Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i)).ToLowerInvariant();
                if (fileName.Contains("garage"))
                {
                    StartCoroutine(LoadSceneAsyncRoutine(i, "ENTERING LUXURY GARAGE..."));
                    return;
                }
            }
            StartCoroutine(LoadSceneAsyncRoutine(0, "ENTERING LUXURY GARAGE..."));
        }

        private void LoadCityScene()
        {
            if (_isLoadingScene) return;
            _audio?.PlayClick();
            _economy.Save();
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
            {
                string fileName = Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i)).ToLowerInvariant();
                if (!fileName.Contains("garage") && (fileName.Contains("delta") || fileName.Contains("city") || fileName.Contains("env")))
                {
                    StartCoroutine(LoadSceneAsyncRoutine(i, "ENTERING OPEN-WORLD CITY..."));
                    return;
                }
            }
            if (SceneManager.sceneCountInBuildSettings > 1)
            {
                StartCoroutine(LoadSceneAsyncRoutine(1, "ENTERING OPEN-WORLD CITY..."));
            }
        }

        private IEnumerator LoadSceneAsyncRoutine(int buildIndex, string label)
        {
            _isLoadingScene = true;
            _loadingLabel = label;
            _loadProgress = 0f;
            yield return null;

            AsyncOperation op = SceneManager.LoadSceneAsync(buildIndex);
            if (op == null)
            {
                _isLoadingScene = false;
                yield break;
            }
            while (!op.isDone)
            {
                _loadProgress = Mathf.Clamp01(op.progress / 0.9f);
                yield return null;
            }
        }

        private void ApplyCursorState()
        {
            Cursor.lockState = _cursorLocked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !_cursorLocked;
        }

        private static Texture2D MakeColorTex(Color c)
        {
            var tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, c);
            tex.Apply();
            return tex;
        }

        private void EnsureStyles()
        {
            if (_stylesReady) return;
            _stylesReady = true;

            _panelTex = MakeColorTex(new Color(0.05f, 0.08f, 0.13f, 0.90f));
            _cardTex = MakeColorTex(new Color(0.09f, 0.13f, 0.20f, 0.94f));
            _accentTex = MakeColorTex(new Color(0.11f, 0.78f, 0.93f, 0.98f));
            _accentHoverTex = MakeColorTex(new Color(0.28f, 0.87f, 1.00f, 1f));
            _btnTex = MakeColorTex(new Color(0.13f, 0.17f, 0.25f, 0.95f));
            _btnHoverTex = MakeColorTex(new Color(0.20f, 0.27f, 0.38f, 0.98f));
            _barBgTex = MakeColorTex(new Color(0.16f, 0.21f, 0.29f, 0.92f));
            _toastTex = MakeColorTex(new Color(0.12f, 0.80f, 0.62f, 0.96f));

            _panelStyle = new GUIStyle(GUI.skin.box)
            {
                normal = { background = _panelTex },
                padding = new RectOffset(14, 14, 10, 10)
            };

            _cardStyle = new GUIStyle(GUI.skin.box)
            {
                normal = { background = _cardTex },
                padding = new RectOffset(10, 10, 8, 8)
            };

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.28f, 0.88f, 1.00f) }
            };

            _subtitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                normal = { textColor = new Color(0.84f, 0.87f, 0.92f) }
            };

            _promptStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { background = _panelTex, textColor = new Color(0.35f, 0.90f, 1.00f) }
            };

            _toastStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { background = _toastTex, textColor = new Color(0.06f, 0.06f, 0.08f) }
            };

            _compassStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { background = _panelTex, textColor = Color.white }
            };

            _speedStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 36,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = Color.white }
            };

            _speedUnitStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = new Color(0.28f, 0.88f, 1.00f) }
            };

            _btnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                normal = { background = _btnTex, textColor = Color.white },
                hover = { background = _btnHoverTex, textColor = Color.white },
                active = { background = _accentTex, textColor = Color.black },
                padding = new RectOffset(8, 8, 6, 6)
            };

            _primaryBtnStyle = new GUIStyle(_btnStyle)
            {
                fontSize = 14,
                normal = { background = _accentTex, textColor = new Color(0.07f, 0.07f, 0.09f) },
                hover = { background = _accentHoverTex, textColor = Color.black },
                padding = new RectOffset(12, 12, 8, 8)
            };
        }

        private void OnGUI()
        {
            EnsureStyles();

            Matrix4x4 prevMatrix = GUI.matrix;
            float scale = _touch.VirtualScale;
            float vw = _touch.VirtualWidth;
            float vh = _touch.VirtualHeight;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

            if (_isLoadingScene)
            {
                float w = 440f;
                float h = 92f;
                GUI.Box(new Rect((vw - w) * 0.5f, (vh - h) * 0.5f, w, h),
                    $"{_loadingLabel}\n{Mathf.RoundToInt(_loadProgress * 100f)}%", _promptStyle);
                GUI.matrix = prevMatrix;
                return;
            }

            if (_isGarageScene)
            {
                DrawGarageHud(vw, vh);
            }
            else if (_isCityScene)
            {
                DrawCityHud(vw, vh);
            }

            // Empire OS Smartphone Overlay
            if (_phoneUi.IsOpen)
            {
                _phoneUi.Draw(
                    vw, vh, _isCityScene, _economy, _missions, _rateManager, _adMob, _audio, _touch, GetActiveWorldPosition(),
                    _panelStyle, _cardStyle, _titleStyle, _subtitleStyle, _labelStyle, _btnStyle, _primaryBtnStyle,
                    LoadCityScene, LoadGarageScene, HandleVipSummon);
            }

            // Live Gold Toast Notification
            if (_economy != null && _economy.ToastTimer > 0f && !string.IsNullOrEmpty(_economy.ActiveToast))
            {
                float tw = 460f;
                float th = 42f;
                GUI.Box(new Rect((vw - tw) * 0.5f, 82f, tw, th), _economy.ActiveToast, _toastStyle);
            }

            GUI.matrix = prevMatrix;
        }

        private void DrawGarageHud(float vw, float vh)
        {
            bool isMobile = Application.isMobilePlatform;

            // Top-left Redesigned Empire & Badges Card
            GUILayout.BeginArea(new Rect(18, 18, 395, 144), _panelStyle);
            GUILayout.Label("SHERU BHAI  |  GARAGE HUB", _titleStyle);
            GUILayout.Label($"${_economy.Data.Cash:N0}  |  {_economy.GetTycoonRank()}  |  Day {_economy.Data.Day}", _subtitleStyle);
            GUILayout.Label($"Badges: {_economy.GetUnlockedBadgeCount()}/{RichLifeEconomy.MilestoneBadges.Length}  |  Ad Unlocks: {_economy.GetTotalAdUnlocksCompleted()}", _labelStyle);
            GUILayout.Space(5);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("EMPIRE [P]", _primaryBtnStyle))
            {
                _audio?.PlayClick();
                _phoneUi.OpenToTab(0);
            }
            if (GUILayout.Button("BADGES", _btnStyle))
            {
                _audio?.PlayClick();
                _phoneUi.OpenToTab(2);
            }
            if (GUILayout.Button(SheruBhaiGameState.MusicMuted ? "Music: OFF" : "Music: ON", _btnStyle))
                _audio.ToggleMusicMute();
            if (!isMobile)
            {
                if (GUILayout.Button("Quit", _btnStyle))
                    Application.Quit();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            // Right-side Categorized Luxury Fleet Drawer (Cars + Bikes)
            if (_garage != null && _garage.VehicleCount > 0 && !_phoneUi.IsOpen)
            {
                float listW = 278f;
                float listH = Mathf.Min(vh - 215f, 460f);
                GUILayout.BeginArea(new Rect(vw - listW - 18f, 18f, listW, listH), _panelStyle);
                GUILayout.Label($"SHOWROOM FLEET ({_garage.VehicleCount})", _subtitleStyle);
                GUILayout.Space(4);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("ALL", _garageFilter == 0 ? _primaryBtnStyle : _btnStyle, GUILayout.Height(24))) _garageFilter = 0;
                if (GUILayout.Button("CARS", _garageFilter == 1 ? _primaryBtnStyle : _btnStyle, GUILayout.Height(24))) _garageFilter = 1;
                if (GUILayout.Button("BIKES", _garageFilter == 2 ? _primaryBtnStyle : _btnStyle, GUILayout.Height(24))) _garageFilter = 2;
                if (GUILayout.Button("OWNED", _garageFilter == 3 ? _primaryBtnStyle : _btnStyle, GUILayout.Height(24))) _garageFilter = 3;
                GUILayout.EndHorizontal();
                GUILayout.Space(4);
                _garageListScroll = GUILayout.BeginScrollView(_garageListScroll);
                for (int i = 0; i < _garage.VehicleCount; i++)
                {
                    string rawV = _garage.GetRawNameAt(i);
                    bool vOwned = _economy.IsVehicleOwned(rawV);
                    string lower = rawV.ToLowerInvariant();
                    bool isBike = lower.Contains("bike") || lower.Contains("scooter") || lower.Contains("cruiser") || lower.Contains("harley") || lower.Contains("cbr") || lower.Contains("yamaha") || lower.Contains("ninja") || lower.Contains("kawasaki") || lower.Contains("kawasaiki");
                    if (_garageFilter == 1 && isBike) continue;
                    if (_garageFilter == 2 && !isBike) continue;
                    if (_garageFilter == 3 && !vOwned) continue;

                    bool selected = i == _garage.SelectedIndex;
                    string prefix = vOwned ? "[OK] " : "[LOCK] ";
                    string label = $"{prefix}{_garage.GetDisplayNameAt(i)}";
                    if (GUILayout.Button(label, selected ? _primaryBtnStyle : _btnStyle))
                    {
                        _garage.SelectIndex(i);
                    }
                }
                GUILayout.EndScrollView();
                GUILayout.EndArea();
            }

            // Bottom-center Redesigned Showroom Dock + Stats + Paint Customizer + Ad/Buy/Drive Actions
            if (!_phoneUi.IsOpen && _garage != null)
            {
                string rawName = _garage.CurrentVehicleRawName;
                bool owned = _economy.IsVehicleOwned(rawName);
                int price = RichLifeEconomy.GetVehiclePrice(rawName);
                int curPaint = _economy.GetVehiclePaintIndex(rawName);
                var stats = RichLifeEconomy.GetVehicleStats(rawName);

                float barW = Mathf.Min(700f, vw - 36f);
                float barH = 192f;
                float bottomMargin = 18f; // Top-center banner never overlaps bottom dock
                GUILayout.BeginArea(new Rect((vw - barW) * 0.5f, vh - barH - bottomMargin, barW, barH), _panelStyle);

                GUILayout.BeginHorizontal();
                if (GUILayout.Button("< PREV", _btnStyle, GUILayout.Width(90), GUILayout.Height(34)))
                    _garage.SelectPrevious();
                GUILayout.FlexibleSpace();
                string badge = owned ? "OWNED" : $"${price:N0}";
                GUILayout.Label($"[{stats.Tier}]  {_garage.CurrentVehicleDisplayName.ToUpperInvariant()}  |  {badge}", _titleStyle);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("NEXT >", _btnStyle, GUILayout.Width(90), GUILayout.Height(34)))
                    _garage.SelectNext();
                GUILayout.EndHorizontal();

                // Vehicle Performance & Prestige Stat Row
                GUILayout.Space(4);
                GUILayout.BeginHorizontal();
                GUILayout.Label($"SPD: {stats.Speed}/100   |   HDL: {stats.Handling}/100   |   PRESTIGE: {stats.Prestige}/100", _labelStyle);
                GUILayout.EndHorizontal();

                // Metallic Paint Customizer Row
                GUILayout.Space(5);
                GUILayout.BeginHorizontal();
                GUILayout.Label("Paint:", _labelStyle, GUILayout.Width(42));
                for (int i = 0; i < RichLifeEconomy.PaintFinishes.Length; i++)
                {
                    var pf = RichLifeEconomy.PaintFinishes[i];
                    string pLabel = i == curPaint ? $"* {pf.Name}" : pf.Name;
                    if (GUILayout.Button(pLabel, i == curPaint ? _primaryBtnStyle : _btnStyle, GUILayout.Height(28)))
                    {
                        if (_economy.TrySetVehiclePaint(rawName, i))
                        {
                            _garage.RefreshCurrentPaint();
                        }
                        else
                        {
                            _audio?.PlayClick();
                            _economy.PushToast($"Need ${pf.Price:N0} for {pf.Name} paint!");
                        }
                    }
                }
                GUILayout.EndHorizontal();

                GUILayout.Space(8);
                GUILayout.BeginHorizontal();
                if (!owned)
                {
                    string vehKey = $"veh:{rawName}";
                    int vehWatches = _economy.GetFeatureAdWatches(vehKey);
                    bool canBuy = _economy.Data.Cash >= price;

                    if (GUILayout.Button($"WATCH AD TO UNLOCK ({vehWatches}/3)", _primaryBtnStyle, GUILayout.Height(42)))
                    {
                        _audio?.PlayClick();
                        _adMob.ShowRewardedForFeature(vehKey, _garage.CurrentVehicleDisplayName);
                    }
                    if (GUILayout.Button($"BUY (${price:N0})", canBuy ? _primaryBtnStyle : _btnStyle, GUILayout.Height(42)))
                    {
                        if (!_economy.TryBuyVehicle(rawName))
                        {
                            _audio?.PlayClick();
                            _economy.PushToast($"Need ${price - _economy.Data.Cash:N0} more — or watch 3 rewarded ads!");
                        }
                    }
                }
                else
                {
                    string playText = isMobile ? "DRIVE IN OPEN-WORLD CITY" : "DRIVE IN OPEN-WORLD CITY  [ENTER]";
                    if (GUILayout.Button(playText, _primaryBtnStyle, GUILayout.Height(42)))
                    {
                        LoadCityScene();
                    }
                }
                GUILayout.EndHorizontal();

                GUILayout.EndArea();
            }
        }

        private void DrawCityHud(float vw, float vh)
        {
            bool inVehicle = _vehicleCtrl.ActiveVehicle != null;
            bool isMobile = Application.isMobilePlatform;
            bool touchUi = _touch.IsTouchUiActive;
            bool nearVehicle = !inVehicle && _nearestVehicle != null && _nearestVehicleDist <= 7.5f;

            // Top-left Sleek Compact Wealth, Badges & Quick Actions Pill
            if (_showControls)
            {
                int passive = _economy.GetTotalPassiveIncome();
                float hudW = 368f;
                float hudH = passive > 0 ? 102f : 90f;
                GUILayout.BeginArea(new Rect(14, 14, hudW, hudH), _panelStyle);

                GUILayout.BeginHorizontal();
                GUILayout.Label($"${_economy.Data.Cash:N0}", _titleStyle);
                GUILayout.FlexibleSpace();
                string streakTag = _economy.Data.ContractStreak > 0 ? $" | STREAK {_economy.Data.ContractStreak}x" : "";
                GUILayout.Label($"Day {_economy.Data.Day} | BADGES {_economy.GetUnlockedBadgeCount()}/{RichLifeEconomy.MilestoneBadges.Length}{streakTag}", _labelStyle);
                GUILayout.EndHorizontal();

                if (passive > 0)
                {
                    Rect barRect = GUILayoutUtility.GetRect(hudW - 28f, 4f);
                    GUI.DrawTexture(barRect, _barBgTex);
                    GUI.DrawTexture(new Rect(barRect.x, barRect.y, barRect.width * _economy.PassiveProgress, barRect.height), _accentTex);
                }

                GUILayout.Space(4);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("EMPIRE", _primaryBtnStyle, GUILayout.Height(28)))
                {
                    _audio?.PlayClick();
                    _phoneUi.OpenToTab(0);
                }
                if (GUILayout.Button("BADGES", _btnStyle, GUILayout.Height(28)))
                {
                    _audio?.PlayClick();
                    _phoneUi.OpenToTab(2);
                }
                if (GUILayout.Button("Garage", _btnStyle, GUILayout.Height(28))) LoadGarageScene();
                if (!inVehicle && _garageSelectedCityCar != null && GUILayout.Button("Car", _btnStyle, GUILayout.Height(28)))
                    _player?.TeleportTo(_garageSelectedCityCar.position + _garageSelectedCityCar.right * -3.2f + Vector3.up * 0.5f);
                if (!inVehicle && _playerBike != null && GUILayout.Button("Bike", _btnStyle, GUILayout.Height(28)))
                    _player?.TeleportTo(_playerBike.position + _playerBike.right * -2.6f + Vector3.up * 0.5f);
                if (!inVehicle && _playerHelicopter != null)
                {
                    bool heliOpen = _economy.IsFeatureUnlocked("concierge:heli");
                    string heliBtn = heliOpen ? "Heli" : "Heli*";
                    if (GUILayout.Button(heliBtn, _btnStyle, GUILayout.Height(28)))
                    {
                        if (heliOpen)
                        {
                            _player?.TeleportTo(_playerHelicopter.position + _playerHelicopter.right * -4.2f + Vector3.up * 0.5f);
                        }
                        else
                        {
                            _audio?.PlayClick();
                            _adMob.ShowRewardedForFeature("concierge:heli", "Private Helicopter", () =>
                                _player?.TeleportTo(_playerHelicopter.position + _playerHelicopter.right * -4.2f + Vector3.up * 0.5f));
                        }
                    }
                }
                GUILayout.EndHorizontal();

                GUILayout.EndArea();
            }

            // Top-center Active Contract Compass OR Quick Contract Launcher
            if (!_phoneUi.IsOpen)
            {
                if (_missions.HasActiveContract)
                {
                    float dist = _missions.GetDistanceMeters(GetActiveWorldPosition());
                    string arrow = _missions.GetCompassArrow(_cam != null ? _cam.transform : null);
                    string timerStr = _missions.HasTimer ? $"  •  {_missions.TimeRemaining:0}s" : "";
                    string text = $"{arrow}  {_missions.ActiveTitle} ({_missions.CurrentStep}/{_missions.TotalSteps})  •  {dist:0}m{timerStr}";
                    GUI.Box(new Rect((vw - 440f) * 0.5f, 16f, 440f, 42f), text, _compassStyle);
                }
                else
                {
                    if (GUI.Button(new Rect((vw - 260f) * 0.5f, 16f, 260f, 38f), "START RICH LIFE CONTRACT", _primaryBtnStyle))
                    {
                        _audio?.PlayClick();
                        _phoneUi.IsOpen = true;
                    }
                }
            }

            // Bottom-center interaction prompt (desktop)
            if (nearVehicle && !touchUi && !_phoneUi.IsOpen)
            {
                string vName = SheruBhaiGameState.FormatVehicleDisplayName(_nearestVehicle.name);
                string verb = _nearestVehicle.name.ToLowerInvariant().Contains("heli") ? "fly" : "drive";
                GUI.Box(new Rect((vw - 380f) * 0.5f, vh - 74f, 380f, 46f),
                    $"Press [E] to {verb} {vName}", _promptStyle);
            }

            // Speedometer while driving/flying
            if (inVehicle && !_phoneUi.IsOpen)
            {
                float w = 175f;
                float h = 86f;
                float yPos = touchUi ? 16f : (vh - h - 18f);
                GUILayout.BeginArea(new Rect(vw - w - 18f, yPos, w, h), _panelStyle);
                GUILayout.Label($"{_vehicleCtrl.SpeedKmh:0}", _speedStyle);
                GUILayout.Label(_vehicleCtrl.IsHelicopter ? "KM/H  •  HELI" : "KM/H  •  NITRO", _speedUnitStyle);
                GUILayout.EndArea();
            }

            // iOS Multi-Touch Controls
            if (touchUi && !_phoneUi.IsOpen)
            {
                string enterLabel = nearVehicle && _nearestVehicle.name.ToLowerInvariant().Contains("heli") ? "FLY\nHELI" : "DRIVE\nCAR";
                _touch.DrawTouchControls(inVehicle, _vehicleCtrl.IsHelicopter, nearVehicle, enterLabel);
            }
        }
    }
}
