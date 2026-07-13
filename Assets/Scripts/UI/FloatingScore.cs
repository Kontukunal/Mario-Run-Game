using UnityEngine;

/// <summary>
/// The little "200" / "1UP" that floats up off a pickup and fades. A world-space
/// TextMesh, so it sits in the scene next to the thing you collected rather than
/// on the HUD canvas.
/// </summary>
public class FloatingScore : MonoBehaviour
{
    public static Font Font;

    float life = 0.9f;
    TextMesh mesh;

    public static void Spawn(Vector3 at, string label)
    {
        var go = new GameObject("Score");
        go.transform.position = at + Vector3.up * 0.6f;

        var tm = go.AddComponent<TextMesh>();
        tm.text = label;
        tm.characterSize = 0.07f;
        tm.fontSize = 64;
        tm.anchor = TextAnchor.LowerCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = Color.white;
        if (Font != null) tm.font = Font;

        var r = go.GetComponent<MeshRenderer>();
        if (Font != null) r.material = Font.material;
        r.sortingLayerName = "Foreground";
        r.sortingOrder = 200;

        go.AddComponent<FloatingScore>().mesh = tm;
    }

    void Update()
    {
        life -= Time.deltaTime;
        transform.position += Vector3.up * 1.6f * Time.deltaTime;

        if (mesh != null)
        {
            var c = mesh.color;
            c.a = Mathf.Clamp01(life / 0.5f);
            mesh.color = c;
        }

        if (life <= 0f) Destroy(gameObject);
    }
}
