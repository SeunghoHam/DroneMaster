using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Routes pointer drag input to one CCTV camera.</summary>
public class CCTVFeedInput : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, IPointerClickHandler
{
    [SerializeField] private CCTVMonitor monitor;
    [SerializeField] private Camera targetCamera;
    [SerializeField, Min(0f)] private float dragThreshold = 5f;

    private Vector2 pointerDownPosition;
    private bool dragging;

    public void Initialize(CCTVMonitor owner, Camera camera)
    {
        monitor = owner;
        targetCamera = camera;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        pointerDownPosition = eventData.position;
        dragging = false;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!dragging && Vector2.Distance(pointerDownPosition, eventData.position) >= dragThreshold)
        {
            dragging = true;
        }

        if (dragging && monitor != null)
            monitor.RotateCamera(targetCamera, eventData.delta);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        dragging = false;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        DoubleClickEvent doubleClick = GetComponentInParent<DoubleClickEvent>();
        if (doubleClick != null) doubleClick.HandlePointerClick(eventData);
    }
}
