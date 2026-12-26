using UnityEngine;

namespace DroneHQ
{
    [DisallowMultipleComponent]
    public sealed class HQResearch : MonoBehaviour
    {
        [SerializeField] private GameObject hologram;
        public GameObject Hologram => hologram;
        public bool IsVisible => hologram != null && hologram.activeSelf;

        public void SetHologram(bool visible)
        {
            if (hologram != null) hologram.SetActive(visible);
        }
        public void ToggleHologram() => SetHologram(!IsVisible);
    }
}
