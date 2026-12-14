using TMPro;
using UnityEngine;

/// <summary>
/// Decoration: the little display on the keypad in the cockpit shows live-looking readouts that change now and
/// then (a slowly drifting value, a small value that jitters around zero and a counter), so the screen looks
/// like a real, working instrument. The numbers mean nothing; they only have to look alive.
/// </summary>
public class KeypadDisplay : MonoBehaviour
{
    public TMP_Text text;
    [Tooltip("Shortest and longest time (seconds) between two updates of the numbers.")]
    public Vector2 updateEvery = new Vector2(0.35f, 1.2f);

    private float next, drift, counter;

    void Start()
    {
        drift = Random.Range(300f, 900f);
        counter = Random.Range(100, 900);
        Refresh();
    }

    void Update()
    {
        if (Time.time < next) return;
        Refresh();
    }

    private void Refresh()
    {
        next = Time.time + Random.Range(updateEvery.x, updateEvery.y);
        drift += Random.Range(-1.8f, 2.4f);                  // slowly wandering main value
        float jitter = Random.Range(-14f, 14f);              // small value around zero
        if (Random.value < 0.35f) counter = (counter + 1) % 1000;
        if (text != null)
            text.text = $"<mspace=0.62em>{drift:0000.00}  {jitter:+00.0;-00.0}  {counter:000}</mspace>";
    }
}
