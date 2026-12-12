using System.Collections.Generic;
using UnityEngine;

namespace ArcaneArena.Match
{
    /// <summary>Respawn location on the floor. The transform's forward is the facing on spawn.</summary>
    public class SpawnPoint : MonoBehaviour
    {
        static readonly List<SpawnPoint> all = new List<SpawnPoint>();
        public static IReadOnlyList<SpawnPoint> All => all;

        void OnEnable() { if (!all.Contains(this)) all.Add(this); }
        void OnDisable() => all.Remove(this);

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.3f, 1f, 0.5f, 0.8f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.9f, 0.5f);
            Gizmos.DrawRay(transform.position + Vector3.up * 0.9f, transform.forward * 1.2f);
        }
    }
}
