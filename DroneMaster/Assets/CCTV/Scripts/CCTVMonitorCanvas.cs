using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Inspector references for the prebuilt dashboard and fullscreen panels.</summary>
public class CCTVMonitorCanvas : MonoBehaviour
{
    [Header("Dashboard Panels")]
    public CCTVPanel mapPanel;
    public CCTVPanel[] cctvPanels = new CCTVPanel[4];
    public CCTVPanel soundSensePanel;
    public CCTVPanel operatorPanel;
    public CCTVPanel statusPanel;
    public CCTVPanel radarPanel;

    [Header("CCTV Render Textures")]
    public RenderTexture[] cameraFeedTextures = new RenderTexture[4];

    [Header("Prebuilt Fullscreen Panels")]
    public GameObject fullscreenMapPanel;
    public GameObject fullscreenCCTVPanel;
    public GameObject fullscreenSoundSensePanel;
    public GameObject fullscreenOperatorPanel;
    public GameObject fullscreenStatusPanel;
    public GameObject fullscreenRadarPanel;

    [Header("Fullscreen CCTV Slots")]
    public CCTVPanel fullscreenCCTVMainPanel;
    public RawImage fullscreenCCTVMainView;
    public GameObject fullscreenRightTopPanel;
    public GameObject fullscreenRightMiddlePanel;
    public GameObject fullscreenRightBottomPanel;

    public MapView DashboardMapView => mapPanel != null ? mapPanel.GetComponentInChildren<MapView>(true) : null;
    public MapView FullscreenMapView => fullscreenMapPanel != null ? fullscreenMapPanel.GetComponentInChildren<MapView>(true) : null;

    public GameObject FullscreenMapPanel => fullscreenMapPanel;
    public GameObject FullscreenCCTVPanel => fullscreenCCTVPanel;
    public GameObject FullscreenRightTopPanel => fullscreenRightTopPanel;
    public GameObject FullscreenRightMiddlePanel => fullscreenRightMiddlePanel;
    public GameObject FullscreenRightBottomPanel => fullscreenRightBottomPanel;

    public CCTVPanel[] DashboardPanels
    {
        get
        {
            var result = new List<CCTVPanel>(9);
            if (mapPanel != null) result.Add(mapPanel);
            if (cctvPanels != null) result.AddRange(cctvPanels);
            if (soundSensePanel != null) result.Add(soundSensePanel);
            if (operatorPanel != null) result.Add(operatorPanel);
            if (statusPanel != null) result.Add(statusPanel);
            if (radarPanel != null) result.Add(radarPanel);
            return result.ToArray();
        }
    }

    public RawImage GetCCTVFeedView(int index)
    {
        if (cctvPanels == null || index < 0 || index >= cctvPanels.Length || cctvPanels[index] == null)
            return null;

        return cctvPanels[index].GetComponentInChildren<RawImage>(true);
    }


    /// <summary>
    /// 
    /// </summary>
    /// <param name="type"></param>
    /// <returns></returns>
    public GameObject GetFullscreenPanel(CCTVPanel.PanelType type)
    {
        switch (type)
        {
            case CCTVPanel.PanelType.Map: return fullscreenMapPanel;
            case CCTVPanel.PanelType.CCTV: return fullscreenCCTVPanel;
            case CCTVPanel.PanelType.SoundSense: return fullscreenSoundSensePanel;
            case CCTVPanel.PanelType.Operator: return fullscreenOperatorPanel;
            case CCTVPanel.PanelType.Status: return fullscreenStatusPanel;
            case CCTVPanel.PanelType.Radar: return fullscreenRadarPanel;
            default: return null;
        }
    }

    public GameObject[] GetAllFullscreenPanels()
    {
        return new[]
        {
            fullscreenMapPanel,
            fullscreenCCTVPanel,
            fullscreenSoundSensePanel,
            fullscreenOperatorPanel,
            fullscreenStatusPanel,
            fullscreenRadarPanel
        };
    }

    public MapView[] GetAllMapViews()
    {
        return GetComponentsInChildren<MapView>(true);
    }
}
