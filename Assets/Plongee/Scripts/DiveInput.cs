using System;
using UnityEngine.InputSystem;

namespace PlongeeVR
{
    /// <summary>Commandes des manettes Quest, doublées au clavier pour essayer sur l'ordinateur.</summary>
    public sealed class DiveInput : IDisposable
    {
        readonly InputActionMap map = new InputActionMap("Plongee");

        public readonly InputAction Fins, Turn, Inflate, Deflate, Lamp, Restart, Aid, GripLeft, GripRight, TriggerLeft, TriggerRight;

        public DiveInput()
        {
            Fins = map.AddAction("Palmes", InputActionType.Value, expectedControlLayout: "Vector2");
            Fins.AddBinding("<XRController>{RightHand}/{Primary2DAxis}");
            Fins.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            Turn = map.AddAction("Tourner", InputActionType.Value, expectedControlLayout: "Vector2");
            Turn.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}");

            Inflate = Button("Gonfler", "<XRController>{LeftHand}/{PrimaryButton}", "<Keyboard>/space");
            Deflate = Button("Purger", "<XRController>{LeftHand}/{SecondaryButton}", "<Keyboard>/c");
            Lamp = Button("Lampe", "<XRController>{RightHand}/{PrimaryButton}", "<Keyboard>/l");
            Restart = Button("Recommencer", "<XRController>{RightHand}/{SecondaryButton}", "<Keyboard>/r");
            Aid = Button("Aide stab", "<XRController>{LeftHand}/{Primary2DAxisClick}", "<Keyboard>/g");
            GripLeft = Axis("Prise gauche", "<XRController>{LeftHand}/{Grip}");
            GripRight = Axis("Prise droite", "<XRController>{RightHand}/{Grip}");
            TriggerLeft = Axis("Gachette gauche", "<XRController>{LeftHand}/{Trigger}");
            TriggerRight = Axis("Gachette droite", "<XRController>{RightHand}/{Trigger}");
            map.Enable();
        }

        InputAction Button(string name, string xr, string key)
        {
            var action = map.AddAction(name, InputActionType.Button, xr);
            action.AddBinding(key);
            return action;
        }

        InputAction Axis(string name, string xr) => map.AddAction(name, InputActionType.Value, xr, expectedControlLayout: "Axis");

        public void Dispose()
        {
            map.Disable();
            map.Dispose();
        }
    }
}
