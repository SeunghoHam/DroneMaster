using UnityEngine;
using UnityEngine.UI;

public class CCTVMonitorCanvas : MonoBehaviour
{
    public RenderTexture[] cameraFeedTextures = new RenderTexture[4];
    public GameObject fullscreenMapPanel;
    public GameObject fullscreenCCTVPanel;
    public CCTVPanel fullscreenCCTVMainPanel;
    public RawImage fullscreenCCTVMainView;

    public MapView FullscreenMapView => fullscreenMapPanel
        ? fullscreenMapPanel.GetComponentInChildren<MapView>(true) : null;

    public GameObject GetFullscreenPanel(CCTVPanel.PanelType type) => type switch
    {
        CCTVPanel.PanelType.Map => fullscreenMapPanel,
        CCTVPanel.PanelType.CCTV => fullscreenCCTVPanel,
        _ => null
    };
}
