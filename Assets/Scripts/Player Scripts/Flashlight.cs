using UnityEngine;

// a cone of light that points wherever the player is looking.
// put this on the Player (or anything in the scene): it makes its own spot light on the Main Camera when the game starts
public class Flashlight : MonoBehaviour
{
    [SerializeField] private Color color = new Color(1f, 0.95f, 0.85f);

    // how bright.
    // light fades quickly with distance, so far walls need a big number
    [Min(0f)]
    [SerializeField] private float intensity = 60f;

    // how far (meters) the light reaches
    [Min(0f)]
    [SerializeField] private float range = 45f;

    // how wide the cone is, in degrees
    [Range(1f, 179f)]
    [SerializeField] private float coneAngle = 65f;

    // the part of the cone at full brightness, the rest fades out to the edge
    [Range(0f, 179f)]
    [SerializeField] private float brightAngle = 30f;

    // where it is held compared to the camera: right, up, forward
    [SerializeField] private Vector3 offset = new Vector3(0f, -0.2f, 0f);

    // shadows look better but cost frame rate
    [SerializeField] private bool castShadows = false;

    private Light spot;

    private void Start()
    {
        Camera view = Camera.main;

        if (view == null)
        {
            Debug.LogError("Flashlight found no camera tagged MainCamera, so there is no light.", this);
            return;
        }

        spot = new GameObject("Flashlight Beam").AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.transform.SetParent(view.transform, false);
        Apply();
    }

    private void OnEnable()
    {
        if (spot != null)
            spot.enabled = true;
    }

    private void OnDisable()
    {
        if (spot != null)
            spot.enabled = false;
    }

    // so changes in the Inspector show while playing
    private void OnValidate()
    {
        if (Application.isPlaying && spot != null)
            Apply();
    }

    private void Apply()
    {
        spot.color = color;
        spot.intensity = intensity;
        spot.range = range;
        spot.spotAngle = coneAngle;
        spot.innerSpotAngle = Mathf.Min(brightAngle, coneAngle);
        spot.shadows = castShadows ? LightShadows.Soft : LightShadows.None;
        spot.transform.localPosition = offset;
    }
}
