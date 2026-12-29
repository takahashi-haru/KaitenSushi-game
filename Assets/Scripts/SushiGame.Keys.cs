using UnityEngine;
using UnityEngine.InputSystem;

// 遊んでいる間のキー（移動とジャンプ）。
// 1こまに1回キーを見る方法だと、画面が重いときに、すばやく押して離したキーを見のがす。
// そこで「押された」という知らせを受け取って数えておき、次のこまで必ず使う。
public partial class SushiGame
{
    InputAction[] keyActions;
    int leftPresses, rightPresses, jumpPresses, spacePresses;

    void OnEnable()
    {
        keyActions = new[]
        {
            WatchKey("leftArrow", () => leftPresses++), WatchKey("a", () => leftPresses++),
            WatchKey("rightArrow", () => rightPresses++), WatchKey("d", () => rightPresses++),
            WatchKey("space", () => { jumpPresses++; spacePresses++; }), WatchKey("upArrow", () => jumpPresses++), WatchKey("w", () => jumpPresses++),
        };
    }

    void OnDisable()
    {
        if (keyActions == null) return;
        foreach (var a in keyActions) a.Dispose();
        keyActions = null;
    }

    static InputAction WatchKey(string key, System.Action pressed)
    {
        // キーごとに分ける（← を押したまま A を押しても、両方とも数える）
        var action = new InputAction(key, InputActionType.Button, "<Keyboard>/" + key);
        action.performed += _ => pressed();
        action.Enable();
        return action;
    }

    // たまっている分を受け取って、空にする
    public void TakeKeys(out int move, out bool jump, out bool space)
    {
        move = Mathf.Clamp(rightPresses - leftPresses, -2, 2);
        jump = jumpPresses > 0;
        space = spacePresses > 0;
        leftPresses = rightPresses = jumpPresses = spacePresses = 0;
    }
}
