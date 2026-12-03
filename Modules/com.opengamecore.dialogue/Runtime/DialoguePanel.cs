using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace OpenGameCore.Dialogue
{
    [RequireComponent(typeof(UIDocument))]
    [AddComponentMenu("OpenGameCore/Dialogue/Dialogue Panel")]
    public sealed class DialoguePanel : MonoBehaviour
    {
        [SerializeField] private DialogueRunner runner;
        [SerializeField, Tooltip("Name of the container in the UIDocument. Empty uses its root.")] private string mountElement;
        [SerializeField] private string startLabel = "Start dialogue";

        private VisualElement panel;
        private Button close;
        private readonly List<(DialogueChoice Choice, Button Button)> choiceButtons = new();

        private void OnEnable()
        {
            if (runner == null)
                return;

            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            VisualElement mount = string.IsNullOrWhiteSpace(mountElement) ? root : root?.Q(mountElement);
            if (mount == null)
            {
                Debug.LogWarning("The Dialogue Panel could not find its mount in the UIDocument.", this);
                return;
            }

            panel = new VisualElement();
            panel.AddToClassList("ogc-dialogue");
            mount.Add(panel);
            runner.Changed += Render;
            Render();
        }

        private void OnDisable()
        {
            if (runner != null)
                runner.Changed -= Render;

            panel?.RemoveFromHierarchy();
            panel = null;
            close = null;
            choiceButtons.Clear();
        }

        private void Render()
        {
            panel.Clear();
            choiceButtons.Clear();
            close = null;
            DialogueNode node = runner.CurrentNode;
            if (node == null)
            {
                AddButton(startLabel, () => runner.TryBegin());
                return;
            }

            var speaker = new Label(node.Speaker);
            speaker.AddToClassList("ogc-dialogue__speaker");
            panel.Add(speaker);
            var line = new Label(node.Line);
            line.AddToClassList("ogc-dialogue__line");
            line.style.whiteSpace = WhiteSpace.Normal;
            panel.Add(line);

            foreach (DialogueChoice choice in node.Choices)
            {
                Button button = AddButton(choice.Text, () => runner.TryChoose(choice.Id));
                button.userData = choice.Id;
                choiceButtons.Add((choice, button));
            }

            close = AddButton("Close", runner.End);
            Update();
        }

        private void Update()
        {
            if (close == null)
                return;

            bool hasChoice = false;
            foreach (var (choice, button) in choiceButtons)
            {
                bool available = runner.IsAvailable(choice);
                hasChoice |= available;
                if (button.enabledSelf == available)
                    continue;

                button.SetEnabled(available);
                button.text = available ? choice.Text : $"{choice.Text} (unavailable)";
            }

            DisplayStyle display = hasChoice ? DisplayStyle.None : DisplayStyle.Flex;
            if (close.style.display.value != display)
                close.style.display = display;
        }

        private Button AddButton(string text, System.Action clicked)
        {
            var button = new Button(clicked) { text = text };
            button.AddToClassList("ogc-dialogue__button");
            panel.Add(button);
            return button;
        }
    }
}
