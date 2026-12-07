using UnityEngine;
using UnityEngine.UI;
using XanaduYonder.Core.Feihualing;
using XanaduYonder.Runtime.Idiom;

namespace XanaduYonder.Runtime.Feihualing
{
    public sealed partial class FeihualingPage
    {
        private FeihualingNotebookStore notebookStore;
        private string notebookWarning;
        private IdiomVirtualList notebookList;
        private RectTransform notebookToast;
        private Text notebookToastText;
        private long notebookToastUntil;

        private bool CanHoldComputerLine => CanInteract && !KeyboardVisible && !input.isFocused &&
            !keyboard.JustClosed && Input.touchCount <= 1;

        private void BuildNotebookToast()
        {
            var surface = UiFactory.Panel(column, "Poetry notebook toast", 132, 112, 456, 56, UiFactory.Ink);
            notebookToast = surface.rectTransform;
            notebookToastText = IdiomUi.Label(notebookToast, "", 12, 0, 432, 56, 22, Color.white, TextAnchor.MiddleCenter);
            notebookToastText.name = "Poetry notebook feedback";
            notebookToast.gameObject.SetActive(false);
        }

        private void EnsureNotebookLoaded()
        {
            if (notebookStore != null) return;
            notebookStore = new FeihualingNotebookStore(Application.persistentDataPath, id => catalog?.FindWork(id));
            notebookStore.LoadNotebook(out notebookWarning);
        }

        private void SaveComputerPoem(PoetryWork work)
        {
            if (!CanHoldComputerLine) return;
            CollectPoem(work, out var message);
            notebookToastText.text = message;
            notebookToastUntil = Now + 1700;
            notebookToast.gameObject.SetActive(true);
        }

        private FeihualingNotebookAddResult CollectPoem(PoetryWork work, out string message)
        {
            EnsureNotebookLoaded();
            var result = notebookStore.Add(work, out message);
            if (result == FeihualingNotebookAddResult.Added && match != null && play.gameObject.activeSelf)
                history.SetCount(match.History.Count, false);
            return result;
        }

        private const float NotebookRowHeight = 108;
        private RectTransform notebookPage, notebookBody;
        private Text notebookEmpty;
        private int expandedNotebookIndex = -1;
        private float notebookCollapsedOffset;
        private bool NotebookOpen => notebookPage != null && notebookPage.gameObject.activeSelf;

        private void BuildNotebookPage()
        {
            notebookPage = UiFactory.Rect(root, "Poetry collection page", 0, 0, 720, 1320);
            var header = UiFactory.Rect(notebookPage, "Poetry notebook header", 0, 0, 720, 104);
            UiFactory.NavigationButton(header, UiIconKind.Back, CloseNotebook, ContentColumn.Navigation());
            IdiomUi.Label(header, "诗词收藏", 170, 31, 380, 66, 35, UiFactory.Ink, TextAnchor.MiddleCenter, true);
            notebookEmpty = IdiomUi.Label(notebookPage, "", ContentColumn.Inset, 126, BodyWidth, 112,
                24, UiFactory.Muted, TextAnchor.UpperLeft);
            notebookList = new IdiomVirtualList(notebookPage, "Scrollable poetry notebook", NotebookRowHeight,
                BindNotebookRow, ToggleNotebookEntry);
            notebookPage.gameObject.SetActive(false);
        }

        private void OpenNotebook()
        {
            if (!CanInteract || loading != null) return;
            SuspendForMenu();
            EnsureNotebookLoaded();
            column.gameObject.SetActive(false);
            notebookPage.gameObject.SetActive(true);
            notebookEmpty.text = notebookWarning ?? (notebookStore.Entries.Count == 0
                ? "还没有收藏。点开任意已答诗句的原诗，即可收藏整首。" : "");
            notebookEmpty.gameObject.SetActive(!string.IsNullOrEmpty(notebookEmpty.text));
            ReflowNotebook();
            notebookList.SetCount(notebookStore.Entries.Count, false);
            notebookList.SetOffset(0);
            notebookList.Tick();
        }

        private void CloseNotebook()
        {
            if (!NotebookOpen) return;
            ClearNotebookBody();
            notebookList.ExpandRow(-1, 0);
            notebookPage.gameObject.SetActive(false);
            column.gameObject.SetActive(true);
            Render();
        }

        private void ReflowNotebook()
        {
            IdiomUi.Place(notebookPage, (root.rect.width - 720) * .5f, 0, 720, root.rect.height);
            var top = notebookEmpty.gameObject.activeSelf ? 238 : 116;
            IdiomUi.Place(notebookList.Viewport, ContentColumn.Inset, top, BodyWidth, root.rect.height - top - 24);
        }

        private void BindNotebookRow(IdiomVirtualList.Row row, int index)
        {
            var entry = notebookStore.Entries[index];
            var current = catalog?.FindWork(entry.WorkId);
            row.Actor.gameObject.SetActive(false);
            row.Button.targetGraphic.color = Color.white;
            PlaceButton(row.Button, 0, 0, BodyWidth, NotebookRowHeight - 10);
            row.Word.text = "《" + (current?.Title ?? entry.Title) + "》";
            row.Word.fontSize = 24;
            row.Word.verticalOverflow = VerticalWrapMode.Truncate;
            IdiomUi.Place(row.Word.rectTransform, 18, 7, BodyWidth - 88, 47);
            row.Pinyin.text = current?.Author ?? entry.Author;
            row.Pinyin.fontSize = 19;
            row.Pinyin.horizontalOverflow = HorizontalWrapMode.Wrap;
            row.Pinyin.verticalOverflow = VerticalWrapMode.Truncate;
            row.Pinyin.color = UiFactory.Muted;
            IdiomUi.Place(row.Pinyin.rectTransform, 18, 53, BodyWidth - 88, 34);
            row.Note.text = "";
            var icon = row.Note.GetComponentInChildren<UiIconGraphic>(true);
            if (icon == null)
            {
                var glyph = UiFactory.Rect(row.Note.transform, "Disclosure", 0, 0, 25, 25);
                glyph.pivot = new Vector2(.5f, .5f);
                glyph.anchoredPosition = Vector2.zero;
                icon = glyph.gameObject.AddComponent<UiIconGraphic>();
                icon.Kind = UiIconKind.Chevron;
                icon.color = UiFactory.Muted;
                icon.raycastTarget = false;
            }
            IdiomUi.Place(row.Note.rectTransform, BodyWidth - 40, 48, 28, 28);
            icon.rectTransform.localRotation = Quaternion.Euler(0, 0, expandedNotebookIndex == index ? 90 : -90);
        }

        private void ClearNotebookBody()
        {
            expandedNotebookIndex = -1;
            if (notebookBody == null) return;
            notebookBody.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(notebookBody.gameObject);
            else DestroyImmediate(notebookBody.gameObject);
            notebookBody = null;
        }

        private void ToggleNotebookEntry(int index)
        {
            if (!NotebookOpen || index < 0 || index >= notebookStore.Entries.Count) return;
            var collapse = expandedNotebookIndex == index;
            if (!collapse)
            {
                var previousGap = expandedNotebookIndex >= 0 && expandedNotebookIndex < index ? notebookBody.rect.height : 0;
                notebookCollapsedOffset = Mathf.Max(0, notebookList.Offset - previousGap);
            }
            ClearNotebookBody();
            var height = 0f;
            if (!collapse)
            {
                expandedNotebookIndex = index;
                var entry = notebookStore.Entries[index];
                var current = catalog?.FindWork(entry.WorkId);
                var top = index * NotebookRowHeight + NotebookRowHeight - 12;
                notebookBody = UiFactory.Panel(notebookList.Content, "Collected verses", 0, top, BodyWidth, 1, Color.white).rectTransform;
                var at = string.IsNullOrEmpty(current?.Source) ? 8 :
                    AddOriginalText(notebookBody, "出处 · " + current.Source, 8, BodyWidth - 36, 19, UiFactory.Muted, inset: 18);
                height = AddPoemBody(notebookBody, current?.Body ?? entry.Body, at, BodyWidth - 36, 18) + 12;
                notebookBody.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            }
            notebookList.ExpandRow(expandedNotebookIndex, height);
            notebookList.SetOffset(collapse ? notebookCollapsedOffset : index * NotebookRowHeight);
        }
    }
}
