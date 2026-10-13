#if UNITY_6000_0_OR_NEWER
using System.Collections;
using System;
using InTheArena.UI;
using UnityEngine;

public sealed class LobbyUIFlowController : MonoBehaviour
{
    private UI_Base m_CurrentPanel;
    private GameObject m_CurrentPanelObject;
    private UI_LobbyNavigationBar m_Navigation;
    private UI_LobbyStagePanel m_Stage;
    private UI_LobbyUnitPanel m_Units;
    private UI_LobbySocialPanel m_Social;
    private GameObject m_UnitsObject;
    private GameObject m_SocialObject;

    public LobbyTab CurrentTab { get; private set; } = LobbyTab.Stage;
    public bool IsWorldOverlayVisible { get; private set; }
    public event Action<bool> WorldOverlayVisibilityChanged;

    /// <summary>로비 화면이 활성화되면 현재 탭의 월드 오버레이 표시 상태를 복원합니다.</summary>
    private void OnEnable()
    {
        RefreshWorldOverlayVisibility();
    }

    /// <summary>로비 화면을 떠나거나 Flow가 꺼지면 월드 오버레이도 숨깁니다.</summary>
    private void OnDisable()
    {
        RefreshWorldOverlayVisibility();
    }

    /// <summary>로비 UI를 찾고 탭 선택을 연결한 뒤 초기 Stage 화면을 표시합니다.</summary>
    private IEnumerator Start()
    {
        UI_LobbyHeader header = FindUiElement<UI_LobbyHeader>();
        m_Navigation = FindUiElement<UI_LobbyNavigationBar>();
        m_Stage = FindUiElement<UI_LobbyStagePanel>();
        m_Units = FindUiElement<UI_LobbyUnitPanel>();
        m_Social = FindUiElement<UI_LobbySocialPanel>();
        m_UnitsObject = FindSceneObject("UI_LobbyUnitPanel");
        m_SocialObject = FindSceneObject("UI_LobbySocialPanel");

        m_Stage?.Refresh();
        header?.Open();
        yield return null;

        m_Navigation?.Open();
        yield return null;

        m_Navigation?.SetSelected(LobbyTab.Stage);

        if (m_Navigation != null)
        {
            m_Navigation.TabSelected -= OnTabSelected;
            m_Navigation.TabSelected += OnTabSelected;
        }

        OnTabSelected(LobbyTab.Stage);
    }

    /// <summary>탭 선택 구독을 해제하여 파괴 후 호출을 방지합니다.</summary>
    private void OnDestroy()
    {
        if (m_Navigation != null)
        {
            m_Navigation.TabSelected -= OnTabSelected;
        }
    }

    /// <summary>탭 패널을 전환하고 월드 영역 표시 가능 여부를 구독자에게 알립니다.</summary>
    private void OnTabSelected(LobbyTab tab)
    {
        CurrentTab = tab;

        if (tab == LobbyTab.Stage)
        {
            m_Stage?.Refresh();
            Show(m_Stage);
        }
        else if (tab == LobbyTab.Units)
        {
            Show(m_Units, m_UnitsObject);
        }
        else
        {
            Show(m_Social, m_SocialObject);
        }

        // 특정 HUD를 직접 참조하지 않고 로비 월드 영역의 표시 가능 여부만 알립니다.
        RefreshWorldOverlayVisibility();
    }

    /// <summary>Stage 탭과 Flow 활성 상태를 함께 반영하여 실제 표시 상태가 바뀔 때 알립니다.</summary>
    private void RefreshWorldOverlayVisibility()
    {
        bool visible = isActiveAndEnabled && (CurrentTab == LobbyTab.Stage);
        if (IsWorldOverlayVisible == visible)
        {
            return;
        }

        IsWorldOverlayVisible = visible;
        WorldOverlayVisibilityChanged?.Invoke(visible);
    }

    /// <summary>등록된 UI를 우선 사용하고, 초기 등록 전에는 씬의 UI를 찾습니다.</summary>
    private static T FindUiElement<T>() where T : UI_Base
    {
        T element = UIManager.Instance?.GetElement<T>();
        if (element != null)
        {
            return element;
        }

        return FindAnyObjectByType<T>(FindObjectsInactive.Include);
    }

    /// <summary>현재 패널을 닫고 선택한 UI 패널을 엽니다.</summary>
    private void Show(UI_Base panel)
    {
        if (panel == null || panel == m_CurrentPanel)
        {
            return;
        }

        m_CurrentPanel?.Close();
        if (m_CurrentPanelObject != null && m_CurrentPanelObject != panel.gameObject)
        {
            m_CurrentPanelObject.SetActive(false);
        }

        panel.Open();
        m_CurrentPanel = panel;
        m_CurrentPanelObject = panel.gameObject;
    }

    /// <summary>UI 컴포넌트가 없는 기존 씬 패널도 대체 경로로 표시합니다.</summary>
    private void Show(UI_Base panel, GameObject fallback)
    {
        if (panel != null)
        {
            Show(panel);
        }
        else
        {
            Show(fallback);
        }
    }

    /// <summary>일반 GameObject 패널을 현재 패널과 교체합니다.</summary>
    private void Show(GameObject panel)
    {
        if (panel == null || panel == m_CurrentPanelObject)
        {
            return;
        }

        m_CurrentPanel?.Close();
        if (m_CurrentPanelObject != null)
        {
            m_CurrentPanelObject.SetActive(false);
        }

        panel.SetActive(true);
        m_CurrentPanel = panel.GetComponent<UI_Base>();
        m_CurrentPanelObject = panel;
    }

    /// <summary>프리팹 에셋을 제외하고 실제 씬에 있는 이름 일치 패널을 찾습니다.</summary>
    private static GameObject FindSceneObject(string objectName)
    {
        Transform[] transforms = Resources.FindObjectsOfTypeAll<Transform>();
        foreach (Transform target in transforms)
        {
            if (target == null || target.name != objectName)
            {
                continue;
            }

            GameObject gameObject = target.gameObject;
            if (gameObject.scene.IsValid())
            {
                return gameObject;
            }
        }

        return null;
    }
}
#endif
