using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SheruBhai.Bootstrap
{
    /// <summary>
    /// 3D Garage Showroom controller: showcases all 15 cars & bikes in Garage.Gangster,
    /// orbits the camera around the active vehicle, supports mouse drag orbit/zoom, and
    /// persists the player's selected vehicle when launching into the City.
    /// </summary>
    public sealed class SheruBhaiGarageController : MonoBehaviour
    {
        private readonly List<GameObject> _showroomVehicles = new List<GameObject>();
        private int _selectedIndex;
        private Camera _cam;
        private SheruBhaiAudioManager _audio;

        private Vector3 _focusPoint = new Vector3(0.2f, 1.8f, 1.6f);
        private float _orbitYaw = 35f;
        private float _orbitPitch = 16f;
        private float _orbitDistance = 6.2f;
        private bool _autoRotate = true;

        public int VehicleCount => _showroomVehicles.Count;
        public int SelectedIndex => _selectedIndex;
        public string CurrentVehicleRawName =>
            _showroomVehicles.Count > 0 ? _showroomVehicles[_selectedIndex].name : SheruBhaiGameState.SelectedVehicleName;
        public GameObject CurrentVehicleObject =>
            _showroomVehicles.Count > 0 ? _showroomVehicles[_selectedIndex] : null;
        public string CurrentVehicleDisplayName =>
            _showroomVehicles.Count > 0
                ? SheruBhaiGameState.FormatVehicleDisplayName(_showroomVehicles[_selectedIndex].name)
                : "Executive Ride";

        private RichLifeEconomy _economy;

        public void Initialize(Camera cam, SheruBhaiAudioManager audio, RichLifeEconomy economy)
        {
            _cam = cam;
            _audio = audio;
            _economy = economy;
            DiscoverShowroomVehicles();
            SelectInitialVehicle();
        }

        public void RefreshCurrentPaint()
        {
            if (CurrentVehicleObject != null && _economy != null)
            {
                RichLifeCarCustomizer.ApplyPaint(CurrentVehicleObject, _economy.GetVehiclePaintIndex(CurrentVehicleRawName));
            }
        }

        private void DiscoverShowroomVehicles()
        {
            _showroomVehicles.Clear();
            var activeScene = SceneManager.GetActiveScene();
            var carsByName = new Dictionary<string, GameObject>();
            var bikesByName = new Dictionary<string, GameObject>();

            // 1. Discover all 15 numbered luxury cars under New_Player_Cars
            var container = GameObject.Find("New_Player_Cars");
            if (container != null)
            {
                foreach (Transform child in container.transform)
                {
                    if (Regex.IsMatch(child.name, @"^\d+\)"))
                    {
                        carsByName[child.name] = child.gameObject;
                    }
                }
            }

            // 2. Discover luxury bikes & scooters (only top-level bike roots, never inner mesh children like "Cruiser Bike-01")
            var bikesContainer = GameObject.Find("Low light Intensity Bikes");
            if (bikesContainer != null)
            {
                foreach (Transform child in bikesContainer.transform)
                {
                    if (!bikesByName.ContainsKey(child.name))
                    {
                        bikesByName[child.name] = child.gameObject;
                    }
                }
            }

            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
            {
                if (t == null || t.gameObject.scene != activeScene) continue;
                if (carsByName.Count == 0 && Regex.IsMatch(t.name, @"^\d+\)") && !carsByName.ContainsKey(t.name))
                {
                    carsByName[t.name] = t.gameObject;
                }
                else if (bikesByName.Count == 0 &&
                         (t.name.StartsWith("Cruiser Bike-01_") || t.name.StartsWith("MIS-Scooter-")) &&
                         !bikesByName.ContainsKey(t.name))
                {
                    bikesByName[t.name] = t.gameObject;
                }
                else if (t.name.ToLowerInvariant().Contains("ninja") && !bikesByName.ContainsKey(t.name))
                {
                    bikesByName[t.name] = t.gameObject;
                }
            }

            var cars = new List<GameObject>(carsByName.Values);
            cars.Sort((a, b) => ExtractLeadingNumber(a.name).CompareTo(ExtractLeadingNumber(b.name)));
            var bikes = new List<GameObject>(bikesByName.Values);
            bikes.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

            _showroomVehicles.AddRange(cars);
            _showroomVehicles.AddRange(bikes);

            foreach (var v in _showroomVehicles)
            {
                FreezeVehicle(v);
                v.SetActive(false);
            }
        }

        private static int ExtractLeadingNumber(string name)
        {
            var m = Regex.Match(name, @"^(\d+)\)");
            return m.Success && int.TryParse(m.Groups[1].Value, out int n) ? n : 999;
        }

        private static void FreezeVehicle(GameObject vehicle)
        {
            foreach (var rb in vehicle.GetComponentsInChildren<Rigidbody>(true))
            {
                rb.isKinematic = true;
            }
            foreach (var c in vehicle.GetComponentsInChildren<Camera>(true))
            {
                if (c.targetTexture == null) c.enabled = false;
            }
            foreach (var al in vehicle.GetComponentsInChildren<AudioListener>(true))
            {
                al.enabled = false;
            }
        }

        private void SelectInitialVehicle()
        {
            if (_showroomVehicles.Count == 0) return;

            _selectedIndex = 0;
            for (int i = 0; i < _showroomVehicles.Count; i++)
            {
                if (_showroomVehicles[i].name == SheruBhaiGameState.SelectedVehicleName)
                {
                    _selectedIndex = i;
                    break;
                }
            }
            ApplySelection();
        }

        public void SelectNext()
        {
            if (_showroomVehicles.Count == 0) return;
            _selectedIndex = (_selectedIndex + 1) % _showroomVehicles.Count;
            _audio?.PlayClick();
            ApplySelection();
        }

        public void SelectPrevious()
        {
            if (_showroomVehicles.Count == 0) return;
            _selectedIndex = (_selectedIndex - 1 + _showroomVehicles.Count) % _showroomVehicles.Count;
            _audio?.PlayClick();
            ApplySelection();
        }

        public void SelectIndex(int idx)
        {
            if (_showroomVehicles.Count == 0) return;
            _selectedIndex = Mathf.Clamp(idx, 0, _showroomVehicles.Count - 1);
            _audio?.PlayClick();
            ApplySelection();
        }

        public string GetRawNameAt(int idx)
        {
            if (idx < 0 || idx >= _showroomVehicles.Count) return "";
            return _showroomVehicles[idx].name;
        }

        public string GetDisplayNameAt(int idx)
        {
            if (idx < 0 || idx >= _showroomVehicles.Count) return "";
            return SheruBhaiGameState.FormatVehicleDisplayName(_showroomVehicles[idx].name);
        }

        private void ApplySelection()
        {
            for (int i = 0; i < _showroomVehicles.Count; i++)
            {
                bool active = i == _selectedIndex;
                var v = _showroomVehicles[i];
                if (active)
                {
                    // Ensure parent chain is active
                    Transform p = v.transform.parent;
                    while (p != null)
                    {
                        if (!p.gameObject.activeSelf) p.gameObject.SetActive(true);
                        p = p.parent;
                    }
                    v.SetActive(true);
                    // Ensure inner 3D model children (e.g. "3D Model" / "Cruiser Bike-01") are active
                    foreach (Transform child in v.GetComponentsInChildren<Transform>(true))
                    {
                        if (child != null && !child.gameObject.activeSelf &&
                            (child.name.Contains("3D Model") || child.name.Contains("Bike") || child.name.Contains("Scooter")))
                        {
                            child.gameObject.SetActive(true);
                        }
                    }
                    SheruBhaiGameState.SelectedVehicleName = v.name;
                    if (_economy != null)
                    {
                        RichLifeCarCustomizer.ApplyPaint(v, _economy.GetVehiclePaintIndex(v.name));
                    }
                    ComputeFocusBounds(v);
                }
                else
                {
                    v.SetActive(false);
                }
            }
        }

        private void ComputeFocusBounds(GameObject vehicle)
        {
            var renderers = vehicle.GetComponentsInChildren<Renderer>(false);
            if (renderers.Length == 0)
            {
                _focusPoint = vehicle.transform.position + Vector3.up * 0.9f;
                return;
            }
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                b.Encapsulate(renderers[i].bounds);
            }
            _focusPoint = b.center + Vector3.up * 0.15f;
            float radius = Mathf.Max(2.2f, b.extents.magnitude);
            _orbitDistance = Mathf.Clamp(radius * 2.15f, 4.8f, 9.5f);
        }

        public void Tick()
        {
            if (_cam == null) return;

            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) SelectPrevious();
            if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) SelectNext();

            Vector2 touchLook = SheruBhaiGameState.GetTouchLookDelta();
            if (touchLook.sqrMagnitude > 0.0001f)
            {
                _autoRotate = false;
                _orbitYaw += touchLook.x * 1.4f;
                _orbitPitch = Mathf.Clamp(_orbitPitch - touchLook.y * 1.1f, 4f, 52f);
            }
            else if (!Application.isMobilePlatform && (Input.GetMouseButton(0) || Input.GetMouseButton(1)))
            {
                _autoRotate = false;
                _orbitYaw += Input.GetAxis("Mouse X") * 3.5f;
                _orbitPitch = Mathf.Clamp(_orbitPitch - Input.GetAxis("Mouse Y") * 2.5f, 4f, 52f);
            }
            else if (_autoRotate)
            {
                _orbitYaw += 14f * Time.deltaTime;
            }

            float scroll = Input.GetAxis("Mouse ScrollWheel") + SheruBhaiGameState.GetTouchPinchZoom();
            if (Mathf.Abs(scroll) > 0.001f)
            {
                _orbitDistance = Mathf.Clamp(_orbitDistance - scroll * 4f, 3.6f, 12f);
            }

            Quaternion rot = Quaternion.Euler(_orbitPitch, _orbitYaw, 0f);
            Vector3 desiredPos = _focusPoint + rot * new Vector3(0f, 0f, -_orbitDistance);
            _cam.transform.position = Vector3.Lerp(_cam.transform.position, desiredPos, 10f * Time.deltaTime);
            _cam.transform.LookAt(_focusPoint);
            _cam.fieldOfView = 52f;
        }
    }
}
