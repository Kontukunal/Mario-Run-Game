using UnityEngine;

/// <summary>
/// Scrolls a layer at a fraction of camera movement and tiles it horizontally
/// so it never runs out. factor 0 = locked to camera (sky), 1 = world-locked.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class Parallax : MonoBehaviour
{
    [Range(0f, 1f)] public float factor = 0.3f;
    public bool tileHorizontally = true;
    public bool lockY = true;

    Transform cam;
    Vector3 start;
    float spanX;

    void Start()
    {
        cam = Camera.main != null ? Camera.main.transform : null;
        start = transform.position;

        var sr = GetComponent<SpriteRenderer>();
        spanX = sr.bounds.size.x;

        if (tileHorizontally && spanX > 0.01f)
        {
            // Two clones flanking the original are enough: the layer only ever
            // drifts by less than one span before we re-center it below.
            for (int i = -1; i <= 1; i += 2)
            {
                var clone = new GameObject(name + "_tile" + i);
                clone.transform.SetParent(transform, false);
                clone.transform.localPosition = new Vector3(spanX * i, 0f, 0f);
                var csr = clone.AddComponent<SpriteRenderer>();
                csr.sprite = sr.sprite;
                csr.sortingLayerID = sr.sortingLayerID;
                csr.sortingOrder = sr.sortingOrder;
                csr.color = sr.color;
                csr.drawMode = sr.drawMode;
                csr.size = sr.size;
            }
        }
    }

    void LateUpdate()
    {
        if (cam == null) return;

        Vector3 p = start + new Vector3(cam.position.x * factor, lockY ? 0f : cam.position.y * factor, 0f);

        if (tileHorizontally && spanX > 0.01f)
        {
            // Keep the strip centred under the camera, snapped to whole spans,
            // so the seams stay off-screen.
            float drift = cam.position.x - p.x;
            p.x += Mathf.Round(drift / spanX) * spanX;
        }

        p.z = start.z;
        transform.position = p;
    }
}
