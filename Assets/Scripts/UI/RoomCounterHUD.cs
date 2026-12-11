using TMPro;
using UnityEngine;


public class RoomCounterHUD : MonoBehaviour
{
    [SerializeField] private RoomChain roomChain;
    [SerializeField] private TMP_Text text;

    [Min(1)]
    [SerializeField] private int fullRedRoom = 100;

    [Header("Outline")]
    [SerializeField] private Color outlineColor = Color.white;

    [Range(0f, 1f)]
    [SerializeField] private float outlineThickness = 0.2f;

    private void Awake()
    {
        if (roomChain == null)
            roomChain = FindAnyObjectByType<RoomChain>();

        if (text != null)
            UiKit.ApplyOutline(text, outlineColor, outlineThickness);
    }

    private void Update()
    {
        if (roomChain == null || text == null)
            return;

        int rooms = roomChain.RoomsPassed;
        float t = Mathf.Clamp01(rooms / (float)fullRedRoom);

        text.text = "Rooms: " + rooms;
        text.color = Color.HSVToRGB(0f, t, t);
    }
}
