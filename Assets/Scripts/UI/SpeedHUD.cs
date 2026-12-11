using TMPro;
using UnityEngine;

public class SpeedHUD : MonoBehaviour
{
    [SerializeField] private CustomPlayerController player;
    [SerializeField] private TMP_Text numberText;

    [Header("Growing")]
    [SerializeField] private float growStartSpeed = 30f;

    [SerializeField] private float maxScaleSpeed = 100f;

    [SerializeField] private float maxScale = 2f;

    [SerializeField] private float scaleSmoothing = 12f;

    private float currentScale = 1f;

    private void Awake()
    {
        if (player == null)
            player = FindAnyObjectByType<CustomPlayerController>();
    }

    private void Update()
    {
        if (player == null || numberText == null)
            return;

        float speed = player.HorizontalSpeed;
        numberText.text = Mathf.RoundToInt(speed).ToString();

        // 1x at growStartSpeed, maxScale at maxScaleSpeed, straight line in between
        float t = Mathf.InverseLerp(growStartSpeed, maxScaleSpeed, speed);
        float targetScale = Mathf.Lerp(1f, maxScale, t);

        currentScale = Mathf.Lerp(currentScale, targetScale, scaleSmoothing * Time.unscaledDeltaTime);

        numberText.rectTransform.localScale = Vector3.one * currentScale;
    }
}
