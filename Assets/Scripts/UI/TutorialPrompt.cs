using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TutorialPrompt : MonoBehaviour
{
    [SerializeField] private RoomChain roomChain;

    [Header("Text (for rooms with a Tutorial Message and no prefab)")]
    [SerializeField] private TMP_FontAsset font;

    [Min(1f)]
    [SerializeField] private float fontSize = 54f;

    [SerializeField] private Color textColor = Color.white;
    [SerializeField] private Color outlineColor = Color.black;

    [Range(0f, 1f)]
    [SerializeField] private float outlineThickness = 0.25f;

    [Min(1f)]
    [SerializeField] private float charactersPerSecond = 30f;

    [Header("Place (read when the game starts)")]
    [Range(0f, 1f)]
    [SerializeField] private float heightOnScreen = 0.25f;

    [Min(100f)]
    [SerializeField] private float width = 1400f;

    [Header("Fade")]
    [Min(0.01f)]
    [SerializeField] private float fadeInSeconds = 1f;

    [Min(0.01f)]
    [SerializeField] private float fadeOutSeconds = 0.4f;

    private CanvasGroup group;
    private Transform canvasTransform;
    private TextMeshProUGUI label;

    // the prefab that is showing now, if any
    private GameObject currentUI;

    // how many letters the text message has, and how far the typing has got (a fraction of a letter counts, so the speed is smooth)
    private int totalCharacters;
    private float typed;

    // 1 while something should be showing, 0 when it should be gone
    private float goal;

    private void Awake()
    {
        if (roomChain == null)
            roomChain = FindAnyObjectByType<RoomChain>();

        if (roomChain == null)
        {
            Debug.LogWarning("TutorialPrompt can't find a RoomChain in this scene, so there are no room messages.", this);
            enabled = false;
            return;
        }

        BuildUI();
    }

    private void OnEnable()
    {
        if (roomChain != null)
            roomChain.RoomEntered += OnRoomEntered;
    }

    private void OnDisable()
    {
        if (roomChain != null)
            roomChain.RoomEntered -= OnRoomEntered;
    }

    // a room with a prefab shows it, and a room with only a message types the message out.
    // either one replaces whatever was up before, straight away.
    // a room with neither fades the old one away
    private void OnRoomEntered(Room room)
    {
        GameObject prefab = room.TutorialUI;
        string message = room.TutorialMessage;
        bool hasMessage = !string.IsNullOrWhiteSpace(message);

        if (prefab == null && !hasMessage)
        {
            goal = 0f;
            return;
        }

        ClearUI();

        if (prefab != null)
        {
            label.gameObject.SetActive(false);
            totalCharacters = 0;
            typed = 0f;

            ShowUI(prefab);

            // a prefab fades in from nothing
            group.alpha = 0f;
            goal = 1f;
            return;
        }
        else
        {
            label.gameObject.SetActive(true);

            // the text is laid out whole, so the lines don't jump around while it types.
            // none of the letters are shown yet
            label.text = message;
            label.maxVisibleCharacters = 0;
            label.ForceMeshUpdate();

            totalCharacters = label.textInfo.characterCount;
            typed = 0f;
        }

        group.alpha = 1f;
        goal = 1f;
    }

    private void Update()
    {
        if (typed < totalCharacters)
        {
            typed += charactersPerSecond * Time.unscaledDeltaTime;
            label.maxVisibleCharacters = Mathf.Min(totalCharacters, Mathf.FloorToInt(typed));
        }

        if (!Mathf.Approximately(group.alpha, goal))
        {
            float seconds = goal > group.alpha ? fadeInSeconds : fadeOutSeconds;
            group.alpha = Mathf.MoveTowards(group.alpha, goal, Time.unscaledDeltaTime / seconds);
        }

        // faded all the way out: the prefab isn't needed any more
        if (goal == 0f && group.alpha <= 0f && currentUI != null)
            ClearUI();
    }

    // makes the prefab on the overlay canvas.
    // a prefab that is a whole Canvas (made by right-clicking in the Hierarchy and choosing UI) is stretched over the screen, since a Canvas has no place of its own.
    // any other prefab keeps the place it was designed in
    private void ShowUI(GameObject prefab)
    {
        currentUI = Instantiate(prefab, canvasTransform, false);

        if (currentUI.GetComponent<Canvas>() != null)
            UiKit.Stretch((RectTransform)currentUI.transform);
    }

    private void ClearUI()
    {
        if (currentUI == null)
            return;

        Destroy(currentUI);
        currentUI = null;
    }

    // a full-screen overlay with one text on it, invisible until the first message.
    // a Tutorial UI prefab is made as another child of the same canvas
    private void BuildUI()
    {
        group = UiKit.BuildOverlay(transform, "Tutorial Prompt Canvas", 50);
        canvasTransform = group.transform;

        label = UiKit.CreateText(canvasTransform, "Message", new Vector2(0.5f, heightOnScreen), new Vector2(width, 300f), font, fontSize, textColor, outlineColor, outlineThickness);
    }
}
