using UnityEngine;
using DroneMaster.Station;
using Transition = FullScreenPassRenderFeatureGlitch.Transition;

public class TestPlayer : MonoBehaviour
{
    [SerializeField] private UIManager uiManager;
    [SerializeField] private GameObject fieldConsole;
    [SerializeField] private DroneMaster.HQWalkthrough.FirstPersonWalk fieldPlayer;
    [SerializeField, Tooltip("CCTV 01–04 순서로 배치한 상호작용 영역")]
    private BoxCollider[] cctvZones;
    [SerializeField] private FullScreenPassRenderFeatureGlitch glitch;
    private Transition pending;
    private int cameraIndex;
    private bool openedFromScreen;
    private CCTVPanelLayoutController layout;
    private CCTVMonitor cctvMonitor;
    private DefenceInputHandler inputHandler;
    private DroneFieldTablet tablet;
    private DroneCraftPanel workshop;

    private void Awake()
    {
        cctvMonitor = GetComponent<CCTVMonitor>();
        if (cctvMonitor == null)
            cctvMonitor = GetComponentInChildren<CCTVMonitor>(true);

        if (fieldConsole)
        {
            layout = fieldConsole.GetComponent<CCTVPanelLayoutController>();
            workshop = fieldConsole.GetComponentInChildren<DroneCraftPanel>(true);
            layout.StandaloneMapClosed += CloseConsole;
        }
        inputHandler = GetComponent<DefenceInputHandler>();
        if (fieldPlayer && DroneFieldTablet.IsTestMap(gameObject.scene))
            tablet = DroneFieldTablet.Create(fieldPlayer, glitch);
    }

    private void OnDestroy()
    {
        if (layout) layout.StandaloneMapClosed -= CloseConsole;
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
        bool resume = fieldPlayer && fieldPlayer.isActiveAndEnabled;
        layout.ReturnToPlayer = resume;
        fieldConsole.SetActive(false);
        if (resume) fieldPlayer.ResumeControl();
    }

    // Let the outgoing overlay finish drawing before switching the input context.
    private void Begin(Transition transition, int index = -1)
    {
        pending = transition;
        cameraIndex = index;
        if (!glitch || !glitch.Prepare(transition)) Commit();
    }

    private void Commit()
    {
        var transition = pending;
        pending = Transition.None;
        if (transition == Transition.Research || transition == Transition.Production)
        {
            layout.enabled = false;
            fieldConsole.SetActive(true);
            workshop.Open(transition == Transition.Research, tablet, ExitWorkshop);
        }
        else if (transition == Transition.WorkshopExit)
        {
            workshop.gameObject.SetActive(false);
            fieldConsole.SetActive(false);
            layout.enabled = true;
            fieldPlayer.ResumeControl();
        }
        else if (transition == Transition.Station)
        {
            if (fieldConsole && fieldConsole.activeSelf) CloseConsole();
            tablet.HandleInput(true, false);
        }
        else if (transition == Transition.StationExit)
        {
            tablet.HandleInput(false, true);
        }
        else if (transition == Transition.Map)
        {
            fieldConsole.SetActive(true);
            cctvMonitor.ShowMap(true);
        }
        else if (transition == Transition.Enter)
        {
            fieldConsole.SetActive(true);
            openedFromScreen = true;
            layout.OpenCCTV(cameraIndex, skipSignal: glitch != null);
        }
        else CloseConsole();
        if (glitch) glitch.Reveal(transition == Transition.Station);
    }

    private void ExitWorkshop()
    {
        if (pending == Transition.None) Begin(Transition.WorkshopExit);
    }

    private void OnDisable()
    {
        pending = Transition.None;
        if (glitch) glitch.StopEffect();
    }

    private void Update()
    {
        if (inputHandler == null) return;
        if (pending != Transition.None) { Commit(); return; }

        bool cancelPressed = inputHandler.m_CancelAction?.WasPressedThisFrame() == true;
        bool toggle = inputHandler.m_ToggleCanvasAction?.WasPressedThisFrame() == true;
        if (tablet)
        {
            if (workshop && workshop.isActiveAndEnabled)
            {
                if (cancelPressed && !workshop.Back()) ExitWorkshop();
                else workshop.ReadTabs();
                return;
            }
            if (toggle && !tablet.IsOpen)
            {
                Begin(Transition.Station);
                return;
            }
            if (cancelPressed && tablet.EscapeClosesStation)
            {
                Begin(Transition.StationExit);
                return;
            }
            if (workshop && !tablet.IsOpen && !fieldConsole.activeSelf &&
                tablet.CheckWorkshop(inputHandler.InteractPressed, out bool research))
            {
                Begin(research ? Transition.Research : Transition.Production);
                return;
            }
            if (tablet.HandleInput(toggle, cancelPressed))
                return;
        }
        if (fieldConsole && cctvMonitor)
        {
            bool map = inputHandler.m_MapAction?.WasPressedThisFrame() == true;
            if (!fieldConsole.activeSelf)
            {
                int index = inputHandler.InteractPressed ? NearbyCamera() : -1;
                if (!toggle && !map && index < 0) return;
                if (index >= 0) Begin(Transition.Enter, index);
                else if (map) Begin(Transition.Map);
                else fieldConsole.SetActive(true);
            }
            else if (toggle || cancelPressed || (openedFromScreen && inputHandler.InteractPressed))
            {
                if (openedFromScreen && !layout.IsShowingMap) Begin(Transition.Exit);
                else
                {
                    if (glitch) glitch.StopEffect();
                    CloseConsole();
                }
            }
            else if (map && !layout.IsShowingMap) Begin(Transition.Map);
            else if (map)
            {
                if (glitch) glitch.StopEffect();
                cctvMonitor.ToggleMap();
            }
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
