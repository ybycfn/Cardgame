using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CardGame.UI
{
    public sealed partial class ChapterTwoManager
    {
        [Serializable]
        private sealed class DialogueBook
        {
            public DialogueEntry[] conversations;
        }

        [Serializable]
        private sealed class DialogueEntry
        {
            public string id;
            public DialogueLine[] lines;
        }

        [Serializable]
        private sealed class DialogueLine
        {
            public string speaker;
            public string text;
        }

        private readonly Dictionary<string, DialogueLine[]> _dialogues =
            new Dictionary<string, DialogueLine[]>(StringComparer.Ordinal);
        [Header("对白")]
        [SerializeField] private TextAsset _dialogueAsset;
        [SerializeField] private RectTransform _dialogueOverlay;
        [SerializeField] private Text _dialogueSpeaker, _dialogueBody, _dialoguePage, _dialogueNext;
        [SerializeField] private Button _dialoguePrevious, _dialogueContinue;
        private DialogueLine[] _activeDialogue;
        private int _dialogueIndex;

        private bool DialogueOpen => _activeDialogue != null;

        private void BindDialogue()
        {
            _dialoguePrevious.onClick.AddListener(() => TurnDialoguePage(-1));
            _dialogueContinue.onClick.AddListener(() => TurnDialoguePage(1));
            LoadDialogues();
        }

        private void LoadDialogues()
        {
            if (!_dialogueAsset)
            {
                Debug.LogError("请为封灯渡场景绑定对白配置。", this);
                return;
            }

            try
            {
                DialogueBook book = JsonUtility.FromJson<DialogueBook>(_dialogueAsset.text);
                if (book?.conversations == null)
                {
                    Debug.LogError("封灯渡对白配置缺少 conversations。", this);
                    return;
                }

                foreach (DialogueEntry entry in book.conversations)
                {
                    if (entry == null || string.IsNullOrWhiteSpace(entry.id) || entry.lines == null ||
                        entry.lines.Length == 0 || Array.Exists(entry.lines,
                            line => line == null || string.IsNullOrWhiteSpace(line.speaker) || string.IsNullOrWhiteSpace(line.text)) ||
                        _dialogues.ContainsKey(entry.id))
                    {
                        Debug.LogError("封灯渡对白条目无效或重复：" + entry?.id, this);
                        continue;
                    }
                    _dialogues.Add(entry.id, entry.lines);
                }
            }
            catch (ArgumentException error)
            {
                Debug.LogError("读取封灯渡对白失败：" + error.Message, this);
            }
        }

        private bool OpenDialogue(string id)
        {
            if (!_worldVisible || DialogueOpen) return false;
            if (!_dialogues.TryGetValue(id, out DialogueLine[] lines))
            {
                Debug.LogError("找不到封灯渡对白：" + id, this);
                return false;
            }

            SetBag(false);
            _player.Stop();
            EventSystem.current?.SetSelectedGameObject(null);
            _activeDialogue = lines;
            _dialogueIndex = 0;
            _interactionPrompt.gameObject.SetActive(false);
            _worldStatusPanel.gameObject.SetActive(false);
            _worldControlsPanel.gameObject.SetActive(false);
            _dialogueOverlay.gameObject.SetActive(true);
            RefreshDialogue();
            return true;
        }

        private void CloseDialogue()
        {
            _activeDialogue = null;
            _dialogueOverlay.gameObject.SetActive(false);
            _worldStatusPanel.gameObject.SetActive(true);
            _worldControlsPanel.gameObject.SetActive(true);
            EventSystem.current?.SetSelectedGameObject(null);
        }

        private void ReadDialogueInput(Keyboard keys)
        {
            if (keys == null) return;
            if (keys.escapeKey.wasPressedThisFrame)
                CloseDialogue();
            else if (keys.backspaceKey.wasPressedThisFrame)
                TurnDialoguePage(-1);
            else if (keys.eKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame ||
                keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame)
                TurnDialoguePage(1);
        }

        private void TurnDialoguePage(int step)
        {
            if (!DialogueOpen) return;
            int next = _dialogueIndex + step;
            if (next < 0) return;
            if (next >= _activeDialogue.Length)
            {
                CloseDialogue();
                return;
            }
            _dialogueIndex = next;
            RefreshDialogue();
        }

        private void RefreshDialogue()
        {
            DialogueLine line = _activeDialogue[_dialogueIndex];
            _dialogueSpeaker.text = line.speaker;
            _dialogueBody.text = line.text;
            _dialoguePage.text = $"{_dialogueIndex + 1} / {_activeDialogue.Length}    空格 / E / 回车继续    Esc 关闭";
            _dialoguePrevious.interactable = _dialogueIndex > 0;
            _dialogueNext.text = _dialogueIndex == _activeDialogue.Length - 1 ? "结束" : "继续";
        }
    }
}
