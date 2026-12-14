using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Setup tool for Offline Mode in the MenuScene.
/// Creates the "Canvas Mode Select" (state between "Press Any Key" and "Login") with two placeholder buttons,
/// "Online" and "Offline", and hooks everything up to the MainMenuManager state events.
/// Usage: open the MenuScene and run Tools > Offline Mode > Setup Mode Select Menu. Then save the scene.
/// </summary>
public static class OfflineModeMenuSetup
{
    private const string ModeSelectCanvasName = "Canvas Mode Select";
    private const string PressAnyKeyTextName = "Press Any Key Text (TMP)";
    private const string LegacyOfflineButtonName = "Play Offline Button"; // created by the previous version of this tool

    [MenuItem("Tools/Offline Mode/Setup Mode Select Menu")]
    private static void SetupModeSelectMenu()
    {
        MainMenuManager mainMenuManager = Object.FindAnyObjectByType<MainMenuManager>(FindObjectsInactive.Include);
        if (mainMenuManager == null)
        {
            EditorUtility.DisplayDialog("Offline Mode", "MainMenuManager não encontrado. Abra a MenuScene primeiro.", "OK");
            return;
        }

        Scene scene = mainMenuManager.gameObject.scene;

        Transform existing = FindInScene(scene, ModeSelectCanvasName);
        if (existing != null)
        {
            Selection.activeGameObject = existing.gameObject;
            EditorUtility.DisplayDialog("Offline Mode", $"'{ModeSelectCanvasName}' já existe na cena (selecionado).", "OK");
            return;
        }

        UI_Login uiLogin = Object.FindAnyObjectByType<UI_Login>(FindObjectsInactive.Include);
        Canvas loginCanvas = uiLogin != null ? uiLogin.GetComponentInParent<Canvas>(true)?.rootCanvas : null;
        if (loginCanvas == null)
        {
            EditorUtility.DisplayDialog("Offline Mode", "Canvas do Login (UI_Login) não encontrado.", "OK");
            return;
        }

        Transform pressAnyKeyText = FindInScene(scene, PressAnyKeyTextName);
        if (pressAnyKeyText == null)
            Debug.LogWarning($"[OfflineModeMenuSetup] '{PressAnyKeyTextName}' não encontrado; ele não será escondido no ModeSelect.");

        Undo.SetCurrentGroupName("Setup Mode Select Menu");
        int undoGroup = Undo.GetCurrentGroup();

        RemoveLegacyOfflineButton(scene);

        // --- Canvas (same settings as Canvas Login) ---
        GameObject canvasGO = new GameObject(ModeSelectCanvasName, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(canvasGO, "Create Mode Select Canvas");
        SceneManager.MoveGameObjectToScene(canvasGO, scene);
        canvasGO.transform.SetParent(loginCanvas.transform.parent, false);
        canvasGO.layer = loginCanvas.gameObject.layer;
        canvasGO.transform.SetSiblingIndex(loginCanvas.transform.GetSiblingIndex() + 1);

        Canvas canvas = canvasGO.AddComponent<Canvas>();
        EditorUtility.CopySerialized(loginCanvas, canvas);

        CanvasScaler loginScaler = loginCanvas.GetComponent<CanvasScaler>();
        CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
        if (loginScaler != null)
            EditorUtility.CopySerialized(loginScaler, scaler);

        canvasGO.AddComponent<GraphicRaycaster>();

        // --- Panel with a centered vertical layout ---
        GameObject panel = new GameObject("Mode Select Panel", typeof(RectTransform));
        panel.layer = canvasGO.layer;
        panel.transform.SetParent(canvasGO.transform, false);
        RectTransform panelRect = (RectTransform)panel.transform;
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.anchoredPosition = new Vector2(0f, -150f);
        panelRect.sizeDelta = new Vector2(500f, 260f);

        VerticalLayoutGroup layout = panel.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = 40f;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = true;

        // Use the same font as the Login button, if there is one
        TMP_FontAsset font = uiLogin.GetComponentInChildren<Button>(true)?.GetComponentInChildren<TMP_Text>(true)?.font;

        Button onlineButton = CreatePlaceholderButton(panel.transform, "Online Button", "Online", font);
        Button offlineButton = CreatePlaceholderButton(panel.transform, "Offline Button", "Offline", font);

        UnityEventTools.AddVoidPersistentListener(onlineButton.onClick, mainMenuManager.PlayOnlineButton);
        UnityEventTools.AddVoidPersistentListener(offlineButton.onClick, mainMenuManager.PlayOfflineButton);

        // Starts disabled; the MainMenuManager enables it in the ModeSelect state
        canvasGO.SetActive(false);

        // --- MainMenuManager state events ---
        Undo.RecordObject(mainMenuManager, "Wire Mode Select Events");

        UnityAction<bool> setModeSelectActive = canvasGO.SetActive;
        UnityEventTools.AddBoolPersistentListener(mainMenuManager.onPressAnyKeyState, setModeSelectActive, false);
        UnityEventTools.AddBoolPersistentListener(mainMenuManager.onLoginState, setModeSelectActive, false);
        UnityEventTools.AddBoolPersistentListener(mainMenuManager.onLobbyState, setModeSelectActive, false);

        if (pressAnyKeyText != null)
            UnityEventTools.AddBoolPersistentListener(mainMenuManager.onModeSelectState, pressAnyKeyText.gameObject.SetActive, false);
        UnityEventTools.AddBoolPersistentListener(mainMenuManager.onModeSelectState, loginCanvas.gameObject.SetActive, false);
        UnityEventTools.AddBoolPersistentListener(mainMenuManager.onModeSelectState, setModeSelectActive, true);

        EditorUtility.SetDirty(mainMenuManager);
        EditorSceneManager.MarkSceneDirty(scene);
        Undo.CollapseUndoOperations(undoGroup);

        Selection.activeGameObject = canvasGO;
        Debug.Log($"[OfflineModeMenuSetup] '{ModeSelectCanvasName}' criado e ligado ao MainMenuManager. Salve a cena.", canvasGO);
    }

    private static Button CreatePlaceholderButton(Transform parent, string name, string label, TMP_FontAsset font)
    {
        GameObject buttonGO = TMP_DefaultControls.CreateButton(new TMP_DefaultControls.Resources());
        buttonGO.name = name;
        buttonGO.layer = parent.gameObject.layer;
        buttonGO.transform.SetParent(parent, false);

        TMP_Text text = buttonGO.GetComponentInChildren<TMP_Text>(true);
        text.gameObject.layer = buttonGO.layer;
        text.text = label;
        text.fontSize = 56;
        text.color = Color.black;
        if (font != null)
            text.font = font;

        return buttonGO.GetComponent<Button>();
    }

    private static void RemoveLegacyOfflineButton(Scene scene)
    {
        Transform legacy = FindInScene(scene, LegacyOfflineButtonName);
        if (legacy == null) return;

        Undo.DestroyObjectImmediate(legacy.gameObject);
        Debug.Log($"[OfflineModeMenuSetup] '{LegacyOfflineButtonName}' (versão anterior) removido.");
    }

    private static Transform FindInScene(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Transform found = FindChildRecursive(root.transform, name);
            if (found != null) return found;
        }

        return null;
    }

    private static Transform FindChildRecursive(Transform parent, string name)
    {
        if (parent.name == name) return parent;

        foreach (Transform child in parent)
        {
            Transform found = FindChildRecursive(child, name);
            if (found != null) return found;
        }

        return null;
    }
}
