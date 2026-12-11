using System.Collections;
using UnityEngine;

/// <summary>Rastro da esquiva: cópias transparentes do próprio desenho do player, que somem.</summary>
public class DodgeGhosts : MonoBehaviour
{
    public static void Play(SpriteRenderer source, float duration)
    {
        if (source == null) return;
        DodgeGhosts g = source.GetComponent<DodgeGhosts>();
        if (g == null) g = source.gameObject.AddComponent<DodgeGhosts>();
        g.StartCoroutine(g.Run(source, duration));
    }

    private IEnumerator Run(SpriteRenderer source, float duration)
    {
        for (float t = 0f; t < duration; t += 0.06f)
        {
            GameObject go = new GameObject("Rastro");
            go.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            go.transform.localScale = source.transform.lossyScale;
            SpriteRenderer r = go.AddComponent<SpriteRenderer>();
            r.sprite = source.sprite;
            r.flipX = source.flipX;
            r.sortingLayerID = source.sortingLayerID;
            r.sortingOrder = source.sortingOrder - 1;
            go.AddComponent<GhostFade>().sprite = r;
            yield return new WaitForSeconds(0.06f);
        }
    }
}

public class GhostFade : MonoBehaviour
{
    public SpriteRenderer sprite;
    private float age;

    private void Update()
    {
        age += Time.deltaTime;
        sprite.color = new Color(0.6f, 0.8f, 1f, Mathf.Lerp(0.45f, 0f, age / 0.25f));
        if (age >= 0.25f) Destroy(gameObject);
    }
}
