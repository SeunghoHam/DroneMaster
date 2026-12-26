using UnityEngine;

namespace DroneHQ
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshRenderer), typeof(MeshFilter))]
    public sealed class HQDisplay : MonoBehaviour
    {
        [SerializeField, Tooltip("화면에 표시할 텍스처 또는 RenderTexture입니다. 비워 두면 기본 화면이 표시됩니다.")]
        private Texture feed;

        private static readonly int MainTex = Shader.PropertyToID("_MainTex");
        private static readonly int Tint = Shader.PropertyToID("_Color");
        private MeshRenderer screen;
        private MaterialPropertyBlock block;

        private void OnEnable() => SetFeed(feed);
        private void Reset() => SetFeed(null);

        private void OnDisable()
        {
            if (screen != null)
                screen.SetPropertyBlock(null);
        }

        // RenderTexture는 한 번만 연결하면 됩니다. null을 전달하면 기본 화면으로 복원합니다.
        public void SetFeed(Texture texture)
        {
            feed = texture;
            if (!isActiveAndEnabled) return;
            if (screen == null) screen = GetComponent<MeshRenderer>();
            if (feed == null)
            {
                screen.SetPropertyBlock(null);
                return;
            }

            block ??= new MaterialPropertyBlock();
            block.SetTexture(MainTex, feed);
            block.SetColor(Tint, Color.white);
            screen.SetPropertyBlock(block);
        }
    }
}
