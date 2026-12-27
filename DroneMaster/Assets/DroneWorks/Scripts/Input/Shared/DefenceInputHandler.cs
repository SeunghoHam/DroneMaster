using UnityEngine;
using UnityEngine.InputSystem;

public class DefenceInputHandler : MonoBehaviour
{
    public InputAction m_ToggleCanvasAction;
    public InputAction m_MapAction;
    public InputAction m_CancelAction;
    private InputAction interact;
    public bool InteractPressed => interact?.WasPressedThisFrame() == true;

    void Start()
    {
        var actions = InputSystem.actions;
        if(actions == null)
        {
            Debug.LogError("InputSystem의 기본 액션 에셋을 찾지 못했습니다. Project Settings의 Input System 설정과 액션 에셋 연결을 확인하세요.", this);
            return;
        }

        m_ToggleCanvasAction = FindAction(actions, "UI/ToggleCanvas", required: true);
        m_MapAction = FindAction(actions, "UI/Map", required: true);
        m_CancelAction = FindAction(actions, "UI/Cancel");
        interact = FindAction(actions, "Player/Interact", required: true);
        EnableAction(interact);
        EnableAction(m_ToggleCanvasAction);
        EnableAction(m_MapAction);
        EnableAction(m_CancelAction);
    }

    private void OnDestroy()
    {
        m_ToggleCanvasAction?.Disable();
        if (m_MapAction != null) m_MapAction.Disable();
        if (m_CancelAction != null) m_CancelAction.Disable();
    }

    private InputAction FindAction(InputActionAsset actions, string actionPath, bool required = false)
    {
        InputAction action = actions.FindAction(actionPath, throwIfNotFound: false);
        if (action == null)
        {
            string message = $"입력 액션 '{actionPath}'을(를) 찾지 못했습니다. 액션 에셋의 액션 맵/이름을 확인하세요.";
            if (required)
                Debug.LogError(message, this);
            else
                Debug.LogWarning(message, this);
        }

        return action;
    }
    private static void EnableAction(InputAction action)
    {
        if (action != null)
            action.Enable();
    }

    
}
