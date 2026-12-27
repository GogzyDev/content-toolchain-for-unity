using UnityEngine;

namespace ContentToolchain.Samples.GettingStarted
{
    /// <summary>
    /// Scales a zone's background sprite to cover the main camera's view, whatever the screen's aspect ratio. The zone
    /// scenes have no camera of their own: the boot scene's camera shows them.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class ZoneBackdrop : MonoBehaviour
    {
        private SpriteRenderer m_Renderer;
        private float m_Aspect;

        private void Awake()
        {
            m_Renderer = GetComponent<SpriteRenderer>();
        }

        private void LateUpdate()
        {
            Camera view = Camera.main;
            if (view == null || !view.orthographic || Mathf.Approximately(view.aspect, m_Aspect) || m_Renderer.sprite == null)
            {
                return;
            }

            m_Aspect = view.aspect;
            Vector2 size = m_Renderer.sprite.bounds.size;
            float height = view.orthographicSize * 2f;
            float scale = Mathf.Max(height / size.y, height * view.aspect / size.x);
            transform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
