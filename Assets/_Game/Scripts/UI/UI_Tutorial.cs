using UnityEngine;

public class UI_Tutorial : MonoBehaviour
{
    [Header("References")]
    public GameObject tutorialWindow;

    private void Awake()
    {
        if(GameManager.AlreadyShownTutorial)
        {
            HideTutorial();
        }
        else
        {
            ShowTutorial();
            GameManager.AlreadyShownTutorial = true;
        }
    }

    // O tutorial agora é reaberto pelo menu de pause (UI_PauseMenu).
    public void ShowTutorial()
    {
        tutorialWindow.gameObject.SetActive(true);
    }

    public void HideTutorial()
    {
        tutorialWindow.gameObject.SetActive(false);
    }
}
