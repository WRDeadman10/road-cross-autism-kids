using UnityEngine;

namespace RoadCross.Signals
{
    /// <summary>
    /// Controls a pedestrian signal head (Stop = red standing figure, Walk = green walking figure)
    /// with a gentle 0.3s cross-fade and zero blinking.
    /// </summary>
    public sealed class PedestrianSignal : MonoBehaviour
    {
        [SerializeField] private Renderer stopLampRenderer;
        [SerializeField] private Renderer walkLampRenderer;
        [SerializeField] private float fadeDuration = 0.3f;

        [Header("Calm Colors")]
        [SerializeField] private Color stopActiveColor = new Color(0.90f, 0.25f, 0.22f, 1f);
        [SerializeField] private Color stopDimColor = new Color(0.20f, 0.08f, 0.08f, 1f);
        [SerializeField] private Color walkActiveColor = new Color(0.24f, 0.80f, 0.42f, 1f);
        [SerializeField] private Color walkDimColor = new Color(0.08f, 0.18f, 0.10f, 1f);

        private MaterialPropertyBlock _stopBlock;
        private MaterialPropertyBlock _walkBlock;
        private float _walkBlend; // 0 = Stop, 1 = Walk
        private float _targetWalkBlend;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            _stopBlock = new MaterialPropertyBlock();
            _walkBlock = new MaterialPropertyBlock();
            SetWalkImmediate(false);
        }

        private void Update()
        {
            if (Mathf.Approximately(_walkBlend, _targetWalkBlend))
            {
                return;
            }

            float speed = fadeDuration > 0f ? 1f / fadeDuration : 100f;
            _walkBlend = Mathf.MoveTowards(_walkBlend, _targetWalkBlend, speed * Time.deltaTime);
            ApplyColors(_walkBlend);
        }

        public void SetWalk(bool walk)
        {
            _targetWalkBlend = walk ? 1f : 0f;
        }

        public void SetWalkImmediate(bool walk)
        {
            _walkBlend = walk ? 1f : 0f;
            _targetWalkBlend = _walkBlend;
            ApplyColors(_walkBlend);
        }

        private void ApplyColors(float walkT)
        {
            float stopT = 1f - walkT;
            Color stopCol = Color.Lerp(stopDimColor, stopActiveColor, stopT);
            Color walkCol = Color.Lerp(walkDimColor, walkActiveColor, walkT);

            ApplyLamp(stopLampRenderer, _stopBlock, stopCol, stopT * 0.7f);
            ApplyLamp(walkLampRenderer, _walkBlock, walkCol, walkT * 0.7f);
        }

        private static void ApplyLamp(Renderer rend, MaterialPropertyBlock block, Color baseCol, float emissionStrength)
        {
            if (rend == null || block == null) return;
            rend.GetPropertyBlock(block);
            block.SetColor(BaseColorId, baseCol);
            block.SetColor(ColorId, baseCol);
            block.SetColor(EmissionColorId, baseCol * emissionStrength);
            rend.SetPropertyBlock(block);
        }
    }
}
