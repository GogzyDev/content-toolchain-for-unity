using UnityEngine;

namespace ContentToolchain.Samples.GettingStarted
{
    /// <summary>Makes a lantern's glow sprite breathe and flicker, so the zones don't look like still pictures.</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class LanternFlicker : MonoBehaviour
    {
        [Tooltip("How much the glow's size and brightness change, from 0 (still) to 1.")]
        [SerializeField, Range(0f, 1f)] private float m_Strength = 0.15f;

        [Tooltip("How fast it flickers.")]
        [SerializeField, Min(0f)] private float m_Speed = 3f;

        private SpriteRenderer m_Renderer;
        private Vector3 m_Scale;
        private float m_Alpha;
        private float m_Seed;

        private void Awake()
        {
            m_Renderer = GetComponent<SpriteRenderer>();
            m_Scale = transform.localScale;
            m_Alpha = m_Renderer.color.a;
            m_Seed = Random.value * 100f;
        }

        private void Update()
        {
            float noise = Mathf.PerlinNoise(m_Seed, Time.time * m_Speed) * 2f - 1f;
            transform.localScale = m_Scale * (1f + noise * m_Strength * 0.5f);
            Color color = m_Renderer.color;
            color.a = m_Alpha * (1f + noise * m_Strength);
            m_Renderer.color = color;
        }
    }
}
