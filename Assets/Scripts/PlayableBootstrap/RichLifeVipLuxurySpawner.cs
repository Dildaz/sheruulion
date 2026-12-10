using UnityEngine;

namespace SheruBhai.Bootstrap
{
    /// <summary>
    /// VIP-exclusive luxury lifestyle spawner in the Open-World City:
    /// summons the game's real BodyguardSquad, ProtocolCar escort, and Chota Sheru
    /// companion prefabs from Assets/Resources/ right next to the player.
    /// </summary>
    public sealed class RichLifeVipLuxurySpawner : MonoBehaviour
    {
        private GameObject _bodyguardsInstance;
        private GameObject _protocolCarInstance;
        private GameObject _sheruCompanionInstance;

        public bool HasBodyguards => _bodyguardsInstance != null;
        public bool HasProtocolCar => _protocolCarInstance != null;
        public bool HasSheruCompanion => _sheruCompanionInstance != null;

        public void ClearAll()
        {
            if (_bodyguardsInstance != null) Destroy(_bodyguardsInstance);
            if (_protocolCarInstance != null) Destroy(_protocolCarInstance);
            if (_sheruCompanionInstance != null) Destroy(_sheruCompanionInstance);
            _bodyguardsInstance = null;
            _protocolCarInstance = null;
            _sheruCompanionInstance = null;
        }

        public GameObject SummonBodyguards(Transform player)
        {
            if (player == null) return null;
            if (_bodyguardsInstance != null) Destroy(_bodyguardsInstance);

            var prefab = Resources.Load<GameObject>("BodyguardSquad");
            if (prefab == null) return null;

            Vector3 pos = GroundedPosition(player.position - player.forward * 3.5f + player.right * 1.5f);
            _bodyguardsInstance = Instantiate(prefab, pos, player.rotation);
            SanitizeSpawnedPrefab(_bodyguardsInstance);
            return _bodyguardsInstance;
        }

        public GameObject SummonProtocolCar(Transform player)
        {
            if (player == null) return null;
            if (_protocolCarInstance != null) Destroy(_protocolCarInstance);

            var prefab = Resources.Load<GameObject>("ProtocolCar");
            if (prefab == null) return null;

            Vector3 pos = GroundedPosition(player.position + player.right * -5.0f + player.forward * 5.0f) + Vector3.up * 0.45f;
            _protocolCarInstance = Instantiate(prefab, pos, player.rotation);
            SanitizeSpawnedPrefab(_protocolCarInstance);
            return _protocolCarInstance;
        }

        public GameObject SummonSheruCompanion(Transform player)
        {
            if (player == null) return null;
            if (_sheruCompanionInstance != null) Destroy(_sheruCompanionInstance);

            var prefab = Resources.Load<GameObject>("SheruBaby");
            if (prefab == null) return null;

            Vector3 pos = GroundedPosition(player.position + player.right * 1.8f + player.forward * 1.4f);
            _sheruCompanionInstance = Instantiate(prefab, pos, player.rotation);
            SanitizeSpawnedPrefab(_sheruCompanionInstance);
            return _sheruCompanionInstance;
        }

        public void TickCompanionFollow(Transform player)
        {
            if (player == null) return;
            if (_sheruCompanionInstance != null)
            {
                Vector3 desired = GroundedPosition(player.position - player.forward * 2.0f + player.right * 1.4f);
                if (Vector3.Distance(_sheruCompanionInstance.transform.position, desired) > 1.2f)
                {
                    _sheruCompanionInstance.transform.position = Vector3.Lerp(_sheruCompanionInstance.transform.position, desired, 4f * Time.deltaTime);
                    Vector3 lookDir = player.position - _sheruCompanionInstance.transform.position;
                    lookDir.y = 0f;
                    if (lookDir.sqrMagnitude > 0.05f)
                    {
                        _sheruCompanionInstance.transform.rotation = Quaternion.Slerp(
                            _sheruCompanionInstance.transform.rotation,
                            Quaternion.LookRotation(lookDir.normalized, Vector3.up),
                            6f * Time.deltaTime);
                    }
                }
            }
        }

        private static Vector3 GroundedPosition(Vector3 pos)
        {
            if (Physics.Raycast(pos + Vector3.up * 10f, Vector3.down, out RaycastHit hit, 40f))
            {
                return hit.point + Vector3.up * 0.1f;
            }
            return pos;
        }

        private static void SanitizeSpawnedPrefab(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Camera>(true))
            {
                if (c.targetTexture == null) c.enabled = false;
            }
            foreach (var al in go.GetComponentsInChildren<AudioListener>(true))
            {
                al.enabled = false;
            }
        }
    }
}
