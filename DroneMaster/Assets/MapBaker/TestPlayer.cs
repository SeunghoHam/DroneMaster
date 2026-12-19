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
    private void Start()
    {
       
    }
    private void Update()
    {
        if (inputHandler == null) return;

        if (uiManager != null)
        {
            if (inputHandler.m_ToggleCanvasAction?.WasPressedThisFrame() == true)
            {
                uiManager.ToggleCanvas();
                return;
            }

            if (!uiManager.IsCCTVActive) return;
        }

        if (cctvMonitor == null) return;

        if (inputHandler.m_MapAction != null && inputHandler.m_MapAction.WasPressedThisFrame())
            cctvMonitor.ToggleMap();

        if (inputHandler.m_CancelAction != null && inputHandler.m_CancelAction.WasPressedThisFrame())
            cctvMonitor.HandleCancel();

        
    }
}
