using UnityEngine;

/// Blaulicht: Das Licht blitzt doppelt, wie bei einem Streifenwagen
[RequireComponent(typeof(Light))]
public class Rundumlicht : MonoBehaviour
{
    Light licht;
    float voll, versatz;
    void Awake()
    {
        licht = GetComponent<Light>();
        voll = licht.intensity;
        versatz = transform.position.x * .37f;
    }
    void Update()
    {
        float t = Mathf.Repeat(Time.time * 1.6f + versatz, 1);
        licht.intensity = t < .12f || t > .2f && t < .32f ? voll : voll * .04f;
    }
}
