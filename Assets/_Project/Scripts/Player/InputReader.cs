using UnityEngine;
using UnityEngine.InputSystem;

namespace HunterAwakening
{
    /// <summary>
    /// All key bindings live here (GDD §12.5). Gameplay scripts only read intent properties.
    /// </summary>
    public class InputReader : MonoBehaviour
    {
        InputAction move, look, sprint, walk, jump, dodge, light, heavy, block, interact,
            ten, ren, zetsu, gyo, ko, hatsu, outputScroll, lockOn, pause, dashboard, previous, next, drillPrimary, save, load, help, quests, useItem;
        InputAction[] all;
        /// <summary>A created Hunter's extra techniques (hatsu.techniques), on 1, 2 and 3.</summary>
        InputAction[] techniques;

        public Vector2 Move => move.ReadValue<Vector2>();
        public Vector2 Look => look.ReadValue<Vector2>();
        public bool SprintHeld => sprint.IsPressed();
        /// <summary>Held to walk slowly (sneaking up on wildlife).</summary>
        public bool WalkHeld => walk.IsPressed();
        public bool JumpPressed => jump.WasPressedThisFrame();
        public bool DodgePressed => dodge.WasPressedThisFrame();
        public bool LightPressed => light.WasPressedThisFrame();
        public bool HeavyPressed => heavy.WasPressedThisFrame();
        public bool BlockHeld => block.IsPressed();
        public bool BlockPressed => block.WasPressedThisFrame();
        public bool InteractPressed => interact.WasPressedThisFrame();
        public bool TenPressed => ten.WasPressedThisFrame();
        public bool RenHeld => ren.IsPressed();
        public bool ZetsuPressed => zetsu.WasPressedThisFrame();
        public bool GyoHeld => gyo.IsPressed();
        public bool KoPressed => ko.WasPressedThisFrame();
        public bool HatsuPressed => hatsu.WasPressedThisFrame();
        public bool HatsuHeld => hatsu.IsPressed();
        /// <summary>The mouse wheel this frame (sets the aura's output): above 0 is up, below 0 down.</summary>
        public float OutputScroll => outputScroll.ReadValue<float>();
        public bool LockOnPressed => lockOn.WasPressedThisFrame();
        public bool PausePressed => pause.WasPressedThisFrame();
        public bool DashboardPressed => dashboard.WasPressedThisFrame();
        public bool PreviousPressed => previous.WasPressedThisFrame();
        public bool NextPressed => next.WasPressedThisFrame();
        public bool DrillPrimaryPressed => drillPrimary.WasPressedThisFrame();
        public bool DrillPrimaryHeld => drillPrimary.IsPressed();
        public bool SavePressed => save.WasPressedThisFrame();
        public bool LoadPressed => load.WasPressedThisFrame();
        public bool HelpPressed => help.WasPressedThisFrame();
        public bool QuestsPressed => quests.WasPressedThisFrame();
        /// <summary>H: a quick heal from the bag (see ItemUse).</summary>
        public bool UseItemPressed => useItem.WasPressedThisFrame();
        public bool TechniquePressed(int i) => techniques[i].WasPressedThisFrame();
        public bool TechniqueHeld(int i) => techniques[i].IsPressed();
        public const int TechniqueSlots = 3;

        void Awake()
        {
            move = new InputAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            move.AddBinding("<Gamepad>/leftStick");

            look = new InputAction("Look", InputActionType.Value);
            look.AddBinding("<Mouse>/delta");
            look.AddBinding("<Gamepad>/rightStick").WithProcessor("scaleVector2(x=12,y=12)");

            sprint = Button("Sprint", "<Keyboard>/leftShift", "<Gamepad>/leftStickPress");
            walk = Button("Walk", "<Keyboard>/leftAlt");
            jump = Button("Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            dodge = Button("Dodge", "<Keyboard>/leftCtrl", "<Keyboard>/c", "<Gamepad>/buttonEast");
            light = Button("LightAttack", "<Mouse>/leftButton", "<Gamepad>/buttonWest");
            heavy = Button("HeavyAttack", "<Mouse>/rightButton", "<Gamepad>/buttonNorth");
            block = Button("Block", "<Keyboard>/q", "<Gamepad>/leftShoulder");
            interact = Button("Interact", "<Keyboard>/e", "<Gamepad>/dpad/up");
            ten = Button("Ten", "<Keyboard>/t", "<Gamepad>/dpad/left");
            ren = Button("Ren", "<Keyboard>/r", "<Gamepad>/rightTrigger");
            zetsu = Button("Zetsu", "<Keyboard>/z", "<Gamepad>/rightStickPress");
            gyo = Button("Gyo", "<Keyboard>/g", "<Gamepad>/leftTrigger");
            ko = Button("Ko", "<Keyboard>/f", "<Gamepad>/rightShoulder");
            hatsu = Button("Hatsu", "<Keyboard>/v", "<Gamepad>/leftStickPress");
            outputScroll = new InputAction("OutputScroll", InputActionType.Value);
            outputScroll.AddBinding("<Mouse>/scroll/y");
            lockOn = Button("LockOn", "<Mouse>/middleButton", "<Keyboard>/x");
            pause = Button("Pause", "<Keyboard>/escape", "<Gamepad>/start");
            dashboard = Button("Dashboard", "<Keyboard>/tab", "<Gamepad>/select");
            previous = Button("Previous", "<Keyboard>/leftBracket", "<Keyboard>/minus", "<Gamepad>/dpad/down");
            next = Button("Next", "<Keyboard>/rightBracket", "<Keyboard>/equals", "<Gamepad>/dpad/right");
            drillPrimary = Button("DrillPrimary", "<Keyboard>/space", "<Mouse>/leftButton", "<Gamepad>/buttonSouth");
            save = Button("Save", "<Keyboard>/f5");
            load = Button("Load", "<Keyboard>/f9");
            help = Button("Help", "<Keyboard>/f1");
            quests = Button("Quests", "<Keyboard>/j");
            useItem = Button("UseItem", "<Keyboard>/h");

            all = new[] { move, look, sprint, walk, jump, dodge, light, heavy, block, interact, ten, ren, zetsu, gyo, ko, hatsu, outputScroll, lockOn, pause,
                          dashboard, previous, next, drillPrimary, save, load, help, quests, useItem };
            techniques = new[] { Button("Technique1", "<Keyboard>/1"), Button("Technique2", "<Keyboard>/2"), Button("Technique3", "<Keyboard>/3") };
            all = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Concat(all, techniques));
        }

        static InputAction Button(string name, params string[] bindings)
        {
            var action = new InputAction(name, InputActionType.Button);
            foreach (var b in bindings) action.AddBinding(b);
            return action;
        }

        void OnEnable() { foreach (var a in all) a.Enable(); }
        void OnDisable() { foreach (var a in all) a.Disable(); }
        void OnDestroy() { foreach (var a in all) a.Dispose(); }
    }
}
