using UnityEngine;

namespace RoadCross.Signals
{
    public enum CarLightState
    {
        Green = 0,
        Amber = 1,
        Red = 2
    }

    /// <summary>
    /// Controls a vehicle traffic light (Green / Amber / Red) with gentle 0.3s transitions.
    /// </summary>
    public sealed class CarSignal : MonoBehaviour
    {
        [SerializeField] private Renderer redLampRenderer;
        [SerializeField] private Renderer amberLampRenderer;
        [SerializeField] private Renderer greenLampRenderer;
        [SerializeField] private float fadeDuration = 0.3f;

        [Header("Calm Colors")]
        [SerializeField] private Color redActive = new Color(0.88f, 0.24f, 0.20f, 1f);
        [SerializeField] private Color redDim = new Color(0.18f, 0.07f, 0.07f, 1f);
        [SerializeField] private Color amberActive = new Color(0.92f, 0.68f, 0.18f, 1f);
        [SerializeField] private Color amberDim = new Color(0.20f, 0.15f, 0.06f, 1f);
        [SerializeField] private Color greenActive = new Color(0.24f, 0.76f, 0.38f, 1f);
        [SerializeField] private Color greenDim = new Color(0.07f, 0.18f, 0.09f, 1f);

        public CarLightState CurrentState { get; private set; } = CarLightState.Green;

        private MaterialPropertyBlock _redBlock;
        private MaterialPropertyBlock _amberBlock;
        private MaterialPropertyBlock _greenBlock;
        private float _r, _a, _g;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            _redBlock = new MaterialPropertyBlock();
            _amberBlock = new MaterialPropertyBlock();
            _greenBlock = new MaterialPropertyBlock();
            SetStateImmediate(CarLightState.Green);
        }

        private void Update()
        {
            float tr = CurrentState == CarLightState.Red ? 1f : 0f;
            float ta = CurrentState == CarLightState.Amber ? 1f : 0f;
            float tg = CurrentState == CarLightState.Green ? 1f : 0f;

            if (Mathf.Approximately(_r, tr) && Mathf.Approximately(_a, ta) && Mathf.Approximately(_g, tg))
            {
                return;
            }

            float speed = fadeDuration > 0f ? 1f / fadeDuration : 100f;
            float step = speed * Time.deltaTime;
            _r = Mathf.MoveTowards(_r, tr, step);
            _a = Mathf.MoveTowards(_a, ta, step);
            _g = Mathf.MoveTowards(_g, tg, step);
            ApplyColors();
        }

        public void SetState(CarLightState state)
        {
            CurrentState = state;
        }

        public void SetStateImmediate(CarLightState state)
        {
            CurrentState = state;
            _r = state == CarLightState.Red ? 1f : 0f;
            _a = state == CarLightState.Amber ? 1f : 0f;
            _g = state == CarLightState.Green ? 1f : 0f;
            ApplyColors();
        }

        private void ApplyColors()
        {
            ApplyLamp(redLampRenderer, _redBlock, Color.Lerp(redDim, redActive, _r), _r * 0.7f);
            ApplyLamp(amberLampRenderer, _amberBlock, Color.Lerp(amberDim, amberActive, _a), _a * 0.7f);
            ApplyLamp(greenLampRenderer, _greenBlock, Color.Lerp(greenDim, greenActive, _g), _g * 0.7f);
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
