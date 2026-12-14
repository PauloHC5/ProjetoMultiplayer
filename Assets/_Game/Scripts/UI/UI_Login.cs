using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class UI_Login : MonoBehaviour
{
    [Header("Events")]
    public UnityEvent onRoomNameEmpty;
    public UnityEvent onRoomNameTooLong;
    public UnityEvent onRoomNameValid;
    public UnityEvent onLoginSuccess;
    
    private string _nickName;

    private void LateUpdate()
    {
        // No keyboard connected (e.g. mobile): Keyboard.current is null.
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        if(keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
        {
            Login();
        }
    }

    public void OnInsertedNickName(string nickName)
    {
        // Without line breaks/control characters and spaces at the ends (" " alone is not a nickname).
        _nickName = TextSanitizer.Clean(nickName, 0);

        CheckNickname();
    }

    public void Login()
    {
        if(!CheckNickname()) return;
        
        onLoginSuccess?.Invoke();
        MainMenuManager.Login(_nickName);
    }
    
    private bool CheckNickname()
    {
        if (string.IsNullOrWhiteSpace(_nickName))
        {
            onRoomNameEmpty?.Invoke();
            return false;
        }
        
        if(_nickName.Length > GameManager.MaxNickNameLength)
        {
            onRoomNameTooLong?.Invoke();
            return false;
        }

        onRoomNameValid?.Invoke();
        return true;
    }
}
