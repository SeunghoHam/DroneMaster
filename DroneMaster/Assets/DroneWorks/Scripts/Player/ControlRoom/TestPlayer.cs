using UnityEngine;
using DroneMaster.Station;

public class TestPlayer : MonoBehaviour
{
    [SerializeField] private UIManager uiManager;
    [SerializeField] private GameObject fieldConsole;
    [SerializeField] private DroneMaster.HQWalkthrough.FirstPersonWalk fieldPlayer;
    [SerializeField, Tooltip("CCTV 01–04 순서로 배치한 상호작용 영역")]
    private BoxCollider[] cctvZones;
    private bool openedFromScreen;
    private CCTVPanelLayoutController layout;
    private CCTVMonitor cctvMonitor;
    private DefenceInputHandler inputHandler;
    private DroneFieldTablet tablet;

    private void Awake()
    {
        cctvMonitor = GetComponent<CCTVMonitor>();
        if (cctvMonitor == null)
            cctvMonitor = GetComponentInChildren<CCTVMonitor>(true);

        if (fieldConsole) layout = fieldConsole.GetComponent<CCTVPanelLayoutController>();
        inputHandler = GetComponent<DefenceInputHandler>();
        if (fieldPlayer && DroneFieldTablet.IsTestMap(gameObject.scene))
            tablet = DroneFieldTablet.Create(fieldPlayer);
    }

    private int NearbyCamera()
    {
        if (!fieldPlayer || !fieldPlayer.isActiveAndEnabled || cctvZones == null) return -1;
        Vector3 position = fieldPlayer.transform.position;
        for (int i = 0; i < cctvZones.Length && i < cctvMonitor.Cameras.Length; i++)
        {
            var zone = cctvZones[i];
            if (zone && zone.enabled && zone.gameObject.activeInHierarchy &&
                (zone.ClosestPoint(position) - position).sqrMagnitude < .000001f)
                return i;
        }
        return -1;
    }

    private void CloseConsole()
    {
        openedFromScreen = false;
        cctvMonitor.ExitFullscreen();
        fieldConsole.SetActive(false);
        if (fieldPlayer && fieldPlayer.isActiveAndEnabled) fieldPlayer.ResumeControl();
    }

    private void Update()
    {
        if (inputHandler == null) return;

        bool cancelPressed = inputHandler.m_CancelAction?.WasPressedThisFrame() == true;
        bool toggle = inputHandler.m_ToggleCanvasAction?.WasPressedThisFrame() == true;
        if (tablet)
        {
            if (toggle && fieldConsole && fieldConsole.activeSelf && cctvMonitor) CloseConsole();
            if (tablet.HandleInput(toggle, cancelPressed, inputHandler.InteractPressed, fieldConsole && fieldConsole.activeSelf))
                return;
        }
        if (fieldConsole && cctvMonitor)
        {
            bool map = inputHandler.m_MapAction?.WasPressedThisFrame() == true;
            if (!fieldConsole.activeSelf)
            {
                int index = inputHandler.InteractPressed ? NearbyCamera() : -1;
                if (!toggle && !map && index < 0) return;
                fieldConsole.SetActive(true);
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                openedFromScreen = index >= 0;
                if (openedFromScreen) layout.OpenCCTV(index);
                else if (map) cctvMonitor.ShowMap(true);
            }
            else if (toggle || (openedFromScreen && (inputHandler.InteractPressed || cancelPressed)) ||
                     (cancelPressed && !layout.IsFullscreenOpen) || (map && cctvMonitor.IsMapShowing()))
                CloseConsole();
            else if (cancelPressed) cctvMonitor.HandleCancel();
            else if (map) cctvMonitor.ToggleMap();
            return;
        }
        if (uiManager != null)
        {
            bool inDroneSelect = uiManager.IsDroneActive;
            if (toggle || (inDroneSelect && cancelPressed))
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
