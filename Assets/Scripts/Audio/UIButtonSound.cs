using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Sonido al pasar el ratón por encima y al pulsar un botón (o cualquier elemento de UI).
// Se añade al mismo objeto que el Button. Si no se asignan sonidos, usa los del AudioConfig.
public class UIButtonSound : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
{
    [SerializeField] private SoundData hoverSound; // Opcional
    [SerializeField] private SoundData clickSound; // Opcional

    private Selectable selectable;

    void Awake()
    {
        selectable = GetComponent<Selectable>();
    }

    // Un botón desactivado no suena
    bool IsInteractable => selectable == null || selectable.IsInteractable();

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (IsInteractable) AudioManager.Play(hoverSound != null ? hoverSound : AudioManager.Sounds.buttonHover);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (IsInteractable) AudioManager.Play(clickSound != null ? clickSound : AudioManager.Sounds.buttonClick);
    }
}
