using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal static class PuzzleView
    {
        public static void Refresh(VisualElement puzzle, StageArt art, ScrapSelection scraps,
            System.Action<int> remove, System.Action write)
        {
            puzzle.Clear();
            var slots = Box("scrap-slots");
            slots.name = "scrap-slots";
            puzzle.Add(slots);
            for (int i = 0; i < scraps.Required; i++)
            {
                int number = i + 1;
                if (i > 0) slots.Add(Box("art-Plus"));
                var item = scraps.At(i);
                var kind = scraps.KindAt(i);
                bool neutral = !scraps.EnforceSlotTypeHint;
                bool text = !neutral && kind == ScrapKind.Text;
                VisualElement slot = item == null
                    ? Box(neutral ? "neutral-slot" : text ? "art-SlotTextEmpty" : "art-SlotImageEmpty")
                    : Control("", () => remove(number), "attached-piece", "remove-scrap-" + number);
                if (item != null) AddPiece(slot, art, item);
                if (item?.Kind == ScrapKind.Image && !neutral)
                    slot.AddToClassList("art-SlotImageFilled");
                var holder = Box("piece-holder");
                holder.name = "scrap-" + number;
                slot.AddToClassList("paper-slot");
                slot.EnableInClassList("text-slot", text || (neutral && item?.Kind == ScrapKind.Text));
                slot.EnableInClassList("neutral-slot", neutral);
                holder.Add(slot);
                slots.Add(holder);
            }
            var writeButton = Control("", write, "write-scraps art-Write", "write-scraps");
            writeButton.SetEnabled(scraps.Items.Count == scraps.Required);
            puzzle.Add(writeButton);
        }

        internal static void AddPiece(VisualElement parent, StageArt art, ScrapPiece piece)
        {
            var image = art.Picture(piece.Kind == ScrapKind.Image ? "Media/" + piece.media : "Words/" + piece.words, "paper-image");
            var cut = art.Cut(piece);
            if (cut?.piece) image.image = cut.piece;
            parent.Add(image);
            var tape = Box("paper-tape art-Tape");
            if (piece.cut?.piece && piece.Kind == ScrapKind.Image)
            {
                image.style.maxWidth = image.image.width;
                image.style.maxHeight = image.image.height;
                parent.style.justifyContent = Justify.Center;
                tape.style.top = Length.Percent(50);
                tape.style.marginTop = -image.image.height / 2 - 6;
            }
            tape.pickingMode = PickingMode.Ignore;
            parent.Add(tape);
        }
    }
}
