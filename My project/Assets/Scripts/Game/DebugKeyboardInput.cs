using UnityEngine;
using UnityEngine.InputSystem;

namespace Heist
{
    /// Editor/laptop testing without phones: WASD/arrows move, Space dash, 1-6 apply statuses to this player.
    [RequireComponent(typeof(PlayerController))]
    public class DebugKeyboardInput : MonoBehaviour
    {
        PlayerController _pc;
        PlayerStatus _st;

        void Awake() { _pc = GetComponent<PlayerController>(); _st = GetComponent<PlayerStatus>(); }

        void Update()
        {
            var k = Keyboard.current;
            if (k == null) return;
            var m = Vector2.zero;
            if (k.aKey.isPressed || k.leftArrowKey.isPressed) m.x -= 1;
            if (k.dKey.isPressed || k.rightArrowKey.isPressed) m.x += 1;
            if (k.wKey.isPressed || k.upArrowKey.isPressed) m.y += 1;
            if (k.sKey.isPressed || k.downArrowKey.isPressed) m.y -= 1;
            _pc.SetMove(m);
            if (k.spaceKey.wasPressedThisFrame) _pc.Dash();
            if (k.digit1Key.wasPressedThisFrame) _st.Add(StatusKind.stunned, 1.5f);
            if (k.digit2Key.wasPressedThisFrame) _st.Add(StatusKind.frozen, 2f);
            if (k.digit3Key.wasPressedThisFrame) _st.Add(StatusKind.sped, 4f);
            if (k.digit4Key.wasPressedThisFrame) _st.Add(StatusKind.reversed, 3f);
            if (k.digit5Key.wasPressedThisFrame) _st.Add(StatusKind.shielded, 6f);
            if (k.eKey.wasPressedThisFrame) GetComponent<PlayerInventory>()?.Use();
            if (k.qKey.wasPressedThisFrame) MatchManager.Instance?.Pass(_pc);
        }
    }
}
