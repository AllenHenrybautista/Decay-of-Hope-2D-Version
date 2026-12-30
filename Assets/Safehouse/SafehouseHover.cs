using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed class SafehouseHover : MonoBehaviour, IPointerEnterHandler
{
    public void OnPointerEnter(PointerEventData data)
    {
        var button = GetComponent<Button>();
        if (button.IsInteractable()) button.Select();
    }
}