using UnityEngine;

public class TestPlayer : MonoBehaviour
{
    [SerializeField] private UIManager uiManager;
    private CCTVMonitor cctvMonitor;
    private DefenceInputHandler inputHandler;

    private void Awake()
    {
        cctvMonitor = GetComponent<CCTVMonitor>();
        if (cctvMonitor == null)
            cctvMonitor = GetComponentInChildren<CCTVMonitor>(true);

        inputHandler = GetComponent<DefenceInputHandler>();
    }

    private void Update()
    {
        if (inputHandler == null) return;

        bool cancelPressed = inputHandler.m_CancelAction?.WasPressedThisFrame() == true;
        if (uiManager != null)
        {
            bool inDroneSelect = uiManager.IsDroneActive;
            if (inputHandler.m_ToggleCanvasAction?.WasPressedThisFrame() == true ||
                (inDroneSelect && cancelPressed))
            {
                uiManager.ToggleCanvas();
                return;
            }

            if (inDroneSelect) return;
        }

        if (cctvMonitor == null) return;

        if (inputHandler.m_MapAction?.WasPressedThisFrame() == true)
            cctvMonitor.ToggleMap();

        if (cancelPressed)
            cctvMonitor.HandleCancel();
    }
}
