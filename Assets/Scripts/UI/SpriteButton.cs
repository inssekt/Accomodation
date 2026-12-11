using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// flipbook button. hover plays through once then keeps wobbling on its last few frames, press plays all the way out
[RequireComponent(typeof(Image))]
public class SpriteButton : MonoBehaviour, IPointerEnterHandler, ISelectHandler, IDeselectHandler
{
    [SerializeField] Sprite[] hover = new Sprite[0];
    [SerializeField] Sprite[] press = new Sprite[0];
    [SerializeField] float hoverFps = 8, pressFps = 12;
    [Tooltip("how many frames at the end of the hover keep looping")]
    [SerializeField] int hoverLoop = 3;

    Image img;
    bool over, pressing;
    float t;

    public float PressTime => press.Length / pressFps;

    void Awake()
    {
        img = GetComponent<Image>();
        if (hover.Length > 0) img.sprite = hover[0];
    }

    void OnEnable()
    {
        pressing = false;
        t = 0;
        over = EventSystem.current && EventSystem.current.currentSelectedGameObject == gameObject;
    }

    public void OnPointerEnter(PointerEventData e)
    {
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(gameObject);
    }

    public void OnSelect(BaseEventData e)
    {
        if (!over) t = 0;
        over = true;
    }

    public void OnDeselect(BaseEventData e) => over = false;

    // plays the press and hands back how long it takes, so the menu can wait for it
    public float Press()
    {
        if (press.Length == 0) return 0;
        StartCoroutine(Pressing());
        return PressTime;
    }

    IEnumerator Pressing()
    {
        pressing = true;
        for (float k = 0; k < PressTime; k += Time.unscaledDeltaTime)
        {
            img.sprite = press[Mathf.Min(press.Length - 1, (int)(k * pressFps))];
            yield return null;
        }
        img.sprite = press[press.Length - 1];
        yield return new WaitForSecondsRealtime(0.15f);
        pressing = false;
        t = 0;
    }

    void Update()
    {
        if (pressing || hover.Length == 0) return;
        if (!over)
        {
            img.sprite = hover[0];
            return;
        }
        t += Time.unscaledDeltaTime;
        int f = (int)(t * hoverFps);
        int loop = Mathf.Clamp(hoverLoop, 1, hover.Length);
        if (f >= hover.Length) f = hover.Length - loop + (f - hover.Length) % loop;
        img.sprite = hover[f];
    }
}
