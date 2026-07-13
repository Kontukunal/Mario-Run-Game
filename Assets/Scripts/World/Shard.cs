using UnityEngine;

/// <summary>A tumbling piece of a broken brick.</summary>
public class Shard : MonoBehaviour
{
    public Vector2 velocity;
    float spin;

    void Start() => spin = Random.Range(-600f, 600f);

    void Update()
    {
        velocity.y += -46f * Time.deltaTime;
        transform.position += (Vector3)velocity * Time.deltaTime;
        transform.Rotate(0f, 0f, spin * Time.deltaTime);
        if (transform.position.y < -8f) Destroy(gameObject);
    }
}
