using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class StatBar : MonoBehaviour
{
    [SerializeField] Vitals vitals;
    [SerializeField] StatType type;

    Image fill;
    Stat stat;

    void Awake() => fill = GetComponent<Image>();

    void OnEnable()
    {
        stat = vitals.GetStat(type);
        stat.Changed += OnChanged;
        OnChanged(stat.Current, stat.max);
    }

    void OnDisable()
    {
        if (stat != null) stat.Changed -= OnChanged;
    }

    void OnChanged(float current, float max) => fill.fillAmount = max > 0f ? current / max : 0f;
}