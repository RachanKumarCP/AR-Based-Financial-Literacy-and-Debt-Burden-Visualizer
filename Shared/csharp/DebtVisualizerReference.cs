using UnityEngine;

namespace DebtSight
{
    public class DebtVisualizerReference : MonoBehaviour, IDebtVisualizer
    {
        [Header("Burden Scaling (Size)")]
        [Tooltip("Scale multiplier at minimum debt (0.25 = 25% of original size)")]
        public float minScaleMultiplier = 0.25f;

        [Tooltip("Scale multiplier at maximum debt (2.5 = 250% of original size)")]
        public float maxScaleMultiplier = 2.5f;

        public float scaleLerpSpeed = 10f;

        [Header("Risk Tinting (Color)")]
        public Color safeColor = new Color(1.0f, 0.84f, 0.0f); // Bright Gold
        public Color dangerColor = new Color(1.0f, 0.05f, 0.05f); // Deep Crimson Red

        public Renderer targetRenderer;

        [Header("Risk Shaking (Instability)")]
        public float maxShakeOffset = 0.05f;
        public float shakeFrequency = 30f;

        private float _targetBurden = 1.0f;
        private float _targetRisk = 0.9f;
        private Vector3 _basePosition;
        private Vector3 _initialScale;
        private Renderer[] _allRenderers;

        private void Awake()
        {
            _basePosition = transform.localPosition;
            _initialScale = transform.localScale;

            _allRenderers = GetComponentsInChildren<Renderer>(true);
            if (targetRenderer == null && _allRenderers.Length > 0)
            {
                targetRenderer = _allRenderers[0];
            }
        }

        private void Update()
        {
            UpdateScale();
            UpdateTint();
            UpdateShake();
        }

        public void SetBurden(float burden)
        {
            _targetBurden = Mathf.Clamp01(burden);
        }

        public void SetRisk(float risk)
        {
            _targetRisk = Mathf.Clamp01(risk);
        }

        private void UpdateScale()
        {
            Vector3 minScale = _initialScale * minScaleMultiplier;
            Vector3 maxScale = _initialScale * maxScaleMultiplier;

            Vector3 desiredScale = Vector3.Lerp(minScale, maxScale, _targetBurden);
            transform.localScale = Vector3.Lerp(transform.localScale, desiredScale, Time.deltaTime * scaleLerpSpeed);
        }

        private void UpdateTint()
        {
            if (_allRenderers == null || _allRenderers.Length == 0)
            {
                _allRenderers = GetComponentsInChildren<Renderer>(true);
                if (_allRenderers == null || _allRenderers.Length == 0) return;
            }

            Color currentColor = Color.Lerp(safeColor, dangerColor, _targetRisk);
            Color emissionColor = Color.Lerp(Color.black, dangerColor * 2.0f, _targetRisk);

            foreach (Renderer rend in _allRenderers)
            {
                if (rend == null) continue;

                foreach (Material mat in rend.materials)
                {
                    if (mat == null) continue;

                    if (mat.HasProperty("_BaseColor"))
                        mat.SetColor("_BaseColor", currentColor);

                    if (mat.HasProperty("_Color"))
                        mat.SetColor("_Color", currentColor);

                    if (mat.HasProperty("_BaseColorFactor"))
                        mat.SetColor("_BaseColorFactor", currentColor);

                    // Red emission glow (cuts through any baked texture)
                    if (mat.HasProperty("_EmissionColor"))
                    {
                        mat.EnableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", emissionColor);
                    }

                    mat.color = currentColor;
                }
            }
        }

        private void UpdateShake()
        {
            if (_targetRisk < 0.25f)
            {
                transform.localPosition = _basePosition;
                return;
            }

            float intensity = Mathf.InverseLerp(0.25f, 1.0f, _targetRisk) * maxShakeOffset;
            float offsetX = (Mathf.PerlinNoise(Time.time * shakeFrequency, 0.0f) - 0.5f) * 2.0f * intensity;
            float offsetZ = (Mathf.PerlinNoise(0.0f, Time.time * shakeFrequency) - 0.5f) * 2.0f * intensity;

            transform.localPosition = _basePosition + new Vector3(offsetX, 0, offsetZ);
        }
    }
}