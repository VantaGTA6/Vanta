using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.UI;

public class UITextEdit : UIControl
{
	public struct TextLineInfo
	{
		public float Width;

		public int StartIndex;

		public int EndIndex;

		public override string ToString()
		{
			return $"{StartIndex} : {EndIndex} : {Width}";
		}
	}

	public struct UndoStep
	{
		public string Text;

		public int SelectionStart;

		public int SelectionEnd;

		public int CaretPos;
	}

	public class TextContextMenu : UIPopupMenu
	{
		public TextContextMenu(UITextEdit textEdit)
		{
			if (textEdit.AllowUndo)
			{
				AddItem("Undo", textEdit.Undo, "Ctrl+Z");
				AddItem("Redo", textEdit.Redo, "Ctrl+Y");
				AddSeparator();
			}
			AddItem("Cut", textEdit.Cut, "Ctrl+X", UIIcons.CutButton.Default);
			AddItem("Copy", textEdit.Copy, "Ctrl+C", UIIcons.CopyButton.Default);
			AddItem("Paste", textEdit.Paste, "Ctrl+V", UIIcons.PasteButton.Default);
			AddSeparator();
			AddItem("Select All", textEdit.SelectAll, "Ctrl+A");
		}
	}

	public UIFont Font = UIFont.SmallFont;

	public string Text = string.Empty;

	public bool Multiline;

	public bool TextWrap;

	public int SelectionStart;

	public int SelectionEnd;

	public int DragStartChar;

	public int DragCurrentChar;

	public int CaretPos;

	public UIControl Caret = new UIControl();

	public UIControl Selection = new UIControl();

	public Stack<UIControl> SelectionHighlightCache = new Stack<UIControl>();

	public Vector2 TextOffset = new Vector2(3f, 1f);

	public UITextAlign TextAlign;

	public UIText TextControl = new UIText { Literal = true };

	public UIChar[] TextBuffer;

	public UICharLayoutInfo[] TextInfoBuffer;

	public TextLineInfo[] TextLineInfos;

	public float LineHeight;

	public int LineCount;

	public int CharCount;

	public float FocusTimer;

	public StringBuilder TextBuilder = new StringBuilder();

	public UIScrollbox ScrollBox;

	public UIControl ScrollArea;

	public LinkedList<UndoStep> UndoList;

	public LinkedList<UndoStep> RedoList;

	public int UndoCountMax = 10;

	public bool AllowUndo = true;

	public bool BackspaceIgnoreSelection;

	public bool NumbersOnly;

	public bool NumberIntsOnly;

	public bool AllowTab;

	public bool KeyStrokeHandled;

	public TextContextMenu ContextMenu;

	public UIHoverAnimColour HoverAnimColour;

	public UIFocusAnimColour FocusAnimColour;

	private bool TextChangedDelayedFlag;

	private float TextChangedDelayedTimer;

	private float TextChangedDelayedTimeout = 0.5f;

	public static Setting SelectionColourSetting = Settings.Register("UI.TextSelectionColour", SettingType.Vector4, new Vector4(0f, 0.45f, 1f, 0.9f));

	public bool IsEditing
	{
		get
		{
			if (!Focused)
			{
				return ContextMenu?.MenuVisible ?? false;
			}
			return true;
		}
	}

	public event UIControlEventHandler OnTextChanged;

	public event UIControlEventHandler OnTextChangedDelayed;

	public event UIControlEventHandler OnEnterPressed;

	public UITextEdit(bool multiline = false, bool animate = true)
	{
		SetDesignSize(300f, multiline ? 90 : 20);
		Multiline = multiline;
		TextWrap = multiline;
		DrawBacking = true;
		CanFocus = true;
		MouseCursor = InputMouseCursor.IBeam;
		LineHeight = Font.TextMetrics.tmHeight;
		ClipChildren = true;
		CaptureKeyStrokes = true;
		UIControl uIControl = this;
		if (multiline)
		{
			CanScroll = true;
			ScrollBox = new UIScrollbox();
			ScrollBox.ContentAutoResize = false;
			ScrollBox.CanFocus = false;
			ScrollBox.ContentPadding = Vector2.Zero;
			Add(ScrollBox);
			uIControl = ScrollBox.ContentArea;
		}
		else
		{
			ScrollArea = new UIControl();
			Add(ScrollArea);
			uIControl = ScrollArea;
		}
		Selection.SetDesignPosition(0f, 0f);
		Selection.SetDesignSize(0f, 0f);
		uIControl.Add(Selection);
		TextControl.SetDesignPosition(0f, 0f);
		TextControl.SetDesignSize(DesignSize);
		TextControl.Anchor = UIAnchor.All;
		TextControl.TextOffset = TextOffset;
		TextControl.TextAlign = TextAlign;
		TextControl.TextWrap = TextWrap;
		TextControl.TextOverflow = true;
		uIControl.Add(TextControl);
		Caret.DrawBacking = true;
		Caret.BackColour = ColourF.Black;
		Caret.SetDesignPosition(3f, 1f);
		Caret.SetDesignSize(1f, LineHeight);
		uIControl.Add(Caret);
		SetSelection(0);
		if (animate)
		{
			HoverAnimColour = new UIHoverAnimColour(this);
			HoverAnimColour.OffColour = new ColourF(1f, 1f, 1f, 0.2f);
			HoverAnimColour.OnColour = new ColourF(1f, 1f, 1f, 0.25f);
			FocusAnimColour = new UIFocusAnimColour(this);
			FocusAnimColour.OnColour = new ColourF(0f, 0f, 0f, 0.05f);
			FocusAnimColour.Additive = true;
			SetAnims(HoverAnimColour, FocusAnimColour);
		}
	}

	public void SetTextWrap(bool wrap)
	{
		wrap = Multiline & wrap;
		if (TextWrap != wrap)
		{
			TextWrap = wrap;
			TextControl.TextWrap = wrap;
			TextControl.TextUpdate = true;
			UpdateTextBuffer();
			SetSelection(0);
		}
	}

	public void SetText(string text, bool setsel = true, bool canundo = true, bool raiseevent = true)
	{
		if (text == null)
		{
			text = string.Empty;
		}
		if (!(Text == text))
		{
			if (canundo)
			{
				AddUndoStep();
			}
			Text = text;
			TextControl.SetText(text);
			UpdateTextBuffer();
			if (setsel)
			{
				SetSelection(0);
			}
			UpdateScrollArea();
			if (raiseevent)
			{
				TextChanged();
			}
		}
	}

	public void SetFont(UIFont font)
	{
		if (Font != font)
		{
			Font = font;
			TextControl.SetFont(font);
			UpdateTextBuffer();
			SetSelection(SelectionStart, SelectionEnd);
		}
	}

	public override void Scroll(float value)
	{
		base.Scroll(value);
		ScrollBox?.Scroll(value);
	}

	public override void DragBegin()
	{
		int mousedCharacterIndex = GetMousedCharacterIndex();
		SetSelection(mousedCharacterIndex);
		DragStartChar = mousedCharacterIndex;
		DragCurrentChar = mousedCharacterIndex;
		FocusTimer = 0f;
		base.DragBegin();
	}

	public override void DragEnd()
	{
		base.DragEnd();
	}

	public override void KeyStroke(in InputKeyStroke key)
	{
		base.KeyStroke(in key);
		if (KeyStrokeHandled)
		{
			KeyStrokeHandled = false;
			return;
		}
		UndoEnable();
		bool flag = false;
		if (key.Pressed)
		{
			bool addsel = (key.Modifier & InputKeys.Shift) != 0;
			bool flag2 = (key.Modifier & InputKeys.Control) != 0;
			switch (key.Key)
			{
			case InputKeys.Home:
				NavigateCaret(-1, 1, addsel, flag2);
				return;
			case InputKeys.End:
				NavigateCaret(1, 1, addsel, flag2);
				return;
			case InputKeys.Left:
				NavigateCaret(-1, 0, addsel, flag2);
				return;
			case InputKeys.Right:
				NavigateCaret(1, 0, addsel, flag2);
				return;
			case InputKeys.Up:
				NavigateCaret(0, -1, addsel, flag2);
				return;
			case InputKeys.Down:
				NavigateCaret(0, 1, addsel, flag2);
				return;
			case InputKeys.Prior:
				NavigateCaret(0, -1, addsel, flag2);
				return;
			case InputKeys.Next:
				NavigateCaret(0, 1, addsel, flag2);
				return;
			case InputKeys.Delete:
				flag = true;
				break;
			case InputKeys.Return:
				if (OnEnterPressed != null)
				{
					OnEnterPressed(this);
				}
				break;
			}
			if (flag2)
			{
				switch (key.Key)
				{
				case InputKeys.A:
					SelectAll();
					return;
				case InputKeys.X:
					Cut();
					return;
				case InputKeys.C:
					Copy();
					return;
				case InputKeys.V:
					Paste();
					return;
				case InputKeys.Z:
					Undo();
					return;
				case InputKeys.Y:
					Redo();
					return;
				case InputKeys.D:
					DuplicateLine();
					return;
				case InputKeys.L:
					DeleteLine();
					return;
				case InputKeys.Back:
					DeleteWord(-1);
					return;
				case InputKeys.Delete:
					DeleteWord(1);
					return;
				}
			}
		}
		char c = key.Char;
		bool flag3 = c == '\b';
		bool flag4 = c == '\r' && Multiline;
		bool flag5 = c == '\t' && AllowTab;
		bool flag6 = char.IsControl(c);
		bool flag7 = (flag | flag3 | flag4 | flag5) || !flag6;
		if (NumbersOnly)
		{
			bool flag8 = IsNumericInputOk(c, out var _);
			flag7 = flag | flag3 | flag8;
		}
		if (flag7)
		{
			if (flag4)
			{
				c = '\n';
			}
			int num = SelectionEnd - SelectionStart;
			int num2 = ((flag3 && (num == 0 || BackspaceIgnoreSelection)) ? (-1) : 0);
			int num3 = ((flag && num == 0) ? 1 : 0);
			int selection = SelectionStart + (flag3 ? num2 : ((!flag) ? 1 : 0));
			int val = SelectionStart + num2;
			int num4 = SelectionEnd + num3;
			TextBuilder.Clear();
			TextBuilder.Append(Text, 0, Math.Max(0, val));
			if (!(flag3 | flag))
			{
				TextBuilder.Append(c);
			}
			TextBuilder.Append(Text, num4, Math.Max(0, Text.Length - num4));
			SetText(TextBuilder.ToString(), setsel: false, canundo: true, raiseevent: false);
			SetSelection(selection);
			TextChanged();
		}
	}

	public override void MouseDown(int button, int clicks)
	{
		base.MouseDown(button, clicks);
		if (button == 0)
		{
			if (clicks == 2)
			{
				SelectWord(CaretPos);
			}
			if (clicks == 3)
			{
				SelectLine(CaretPos);
			}
			if (clicks == 4)
			{
				SelectAll();
			}
		}
		if (button == 1)
		{
			ShowContextMenu();
		}
	}

	public override void RenderThreadSync()
	{
		if (Dragging)
		{
			int mousedCharacterIndex = GetMousedCharacterIndex();
			if (mousedCharacterIndex != DragCurrentChar)
			{
				SetSelection(DragStartChar, mousedCharacterIndex);
				DragCurrentChar = mousedCharacterIndex;
			}
		}
		bool isEditing = IsEditing;
		Selection.Visible = isEditing;
		Caret.Visible = isEditing && FloatUtil.Frac(FocusTimer) < 0.5f;
		if (isEditing)
		{
			FocusTimer += Canvas.ElapsedTime;
		}
		base.RenderThreadSync();
	}

	public override void AnchorChildren()
	{
		if (Multiline)
		{
			UpdateScrollArea();
		}
		else
		{
			TextControl.DesignSize = Size;
		}
		base.AnchorChildren();
		UpdateTextBuffer();
		SetSelection(SelectionStart, SelectionEnd);
	}

	private void UpdateScrollArea()
	{
		if (Multiline)
		{
			Vector2 value = new Vector2(Size.X, (float)LineCount * LineHeight + TextOffset.Y + 2f);
			Vector3 designSize = new Vector3(value, 0f);
			TextControl.SetDesignSize(designSize);
			ScrollBox.ContentArea.SetDesignSize(designSize);
			ScrollBox.SetDesignSize(Size);
			ScrollBox.UpdateScrollBars();
		}
	}

	private void UpdateTextBuffer()
	{
		int num = Text?.Length ?? 0;
		if (TextBuffer != null)
		{
			if (num > TextBuffer.Length)
			{
				TextBuffer = new UIChar[num * 2];
				TextInfoBuffer = new UICharLayoutInfo[num * 2];
			}
		}
		else
		{
			TextBuffer = new UIChar[num + 1];
			TextInfoBuffer = new UICharLayoutInfo[num + 1];
		}
		if (Font == null)
		{
			return;
		}
		bool textWrap = TextWrap;
		bool canoverflow = true;
		bool autoellipsis = false;
		UIFont.TextLayoutResult textLayoutResult = Font.LayoutChars(Text, TextBuffer, TextAlign, Size.XY() - TextOffset, textWrap, canoverflow, autoellipsis, TextInfoBuffer);
		LineCount = Math.Max(1, textLayoutResult.LineCount);
		CharCount = textLayoutResult.CharCount;
		if (TextLineInfos != null)
		{
			if (LineCount > TextLineInfos.Length)
			{
				TextLineInfos = new TextLineInfo[LineCount * 2];
			}
		}
		else
		{
			TextLineInfos = new TextLineInfo[LineCount];
		}
		for (int i = 0; i < LineCount; i++)
		{
			TextLineInfos[i] = default;
		}
		int num2 = 0;
		int num3 = 0;
		for (int j = 0; j < num; j++)
		{
			ref UICharLayoutInfo reference = ref TextInfoBuffer[j];
			if (reference.LineIndex > num2)
			{
				if (j == 0)
				{
					continue;
				}
				ref UICharLayoutInfo reference2 = ref TextInfoBuffer[num3];
				ref TextLineInfo reference3 = ref TextLineInfos[num2];
				reference3.EndIndex = j;
				reference3.Width = reference2.OffsetX + (float)reference2.CellIncrement;
				num2 = reference.LineIndex;
				TextLineInfos[num2].StartIndex = j;
			}
			num3 = j;
		}
		ref TextLineInfo reference4 = ref TextLineInfos[num2];
		ref UICharLayoutInfo reference5 = ref TextInfoBuffer[num3];
		reference4.Width = reference5.OffsetX + (float)reference5.CellIncrement;
		reference4.EndIndex = num3 + 1;
		for (int k = num2 + 1; k < LineCount; k++)
		{
			ref TextLineInfo reference6 = ref TextLineInfos[k];
			reference6.StartIndex = num3 + 1;
			reference6.EndIndex = num3 + 2;
			reference6.Width = 0f;
			num3++;
		}
	}

	protected virtual void TextChanged()
	{
		TextChangedDelayedTimer = 0f;
		TextChangedDelayedFlag = true;
		if (OnTextChanged != null)
		{
			OnTextChanged(this);
		}
	}

	protected virtual void TextChangedDelayed()
	{
		TextChangedDelayedFlag = false;
		if (OnTextChangedDelayed != null)
		{
			OnTextChangedDelayed(this);
		}
	}

	public void SetTextChangedDelay(float delay = 0.2f)
	{
		TextChangedDelayedTimeout = delay;
		SetNeedsUpdate(needsUpdate: true);
	}

	public override void Update()
	{
		base.Update();
		if (TextChangedDelayedFlag)
		{
			if (TextChangedDelayedTimer >= TextChangedDelayedTimeout)
			{
				TextChangedDelayed();
			}
			else
			{
				TextChangedDelayedTimer += Canvas.ElapsedTime;
			}
		}
	}

	public int GetCharacterLine(int i)
	{
		if (i <= 0)
		{
			return 0;
		}
		if (i >= Text.Length)
		{
			i = Text.Length - 1;
		}
		return TextInfoBuffer[i].LineIndex;
	}

	public Vector2 GetCharacterPos(int i)
	{
		if (i <= 0)
		{
			return Vector2.Zero;
		}
		if (i >= Text.Length)
		{
			int num = LineCount - 1;
			return new Vector2(TextLineInfos[num].Width, (float)num * LineHeight);
		}
		ref UICharLayoutInfo reference = ref TextInfoBuffer[i];
		return new Vector2(reference.OffsetX, (float)reference.LineIndex * LineHeight);
	}

	public int GetCharacterIndex(Vector2 p)
	{
		if (TextBuffer == null)
		{
			return 0;
		}
		int num = Math.Max(0, Math.Min(LineCount - 1, (int)(p.Y / LineHeight)));
		ref TextLineInfo reference = ref TextLineInfos[num];
		for (int i = reference.StartIndex; i < reference.EndIndex; i++)
		{
			ref UICharLayoutInfo reference2 = ref TextInfoBuffer[i];
			if (reference2.OffsetX + (float)reference2.CellIncrement * 0.5f > p.X)
			{
				return i;
			}
		}
		bool flag = reference.EndIndex == Text.Length;
		return reference.EndIndex - ((!flag) ? 1 : 0);
	}

	public int GetMousedCharacterIndex()
	{
		Vector2 p = TextControl.GetClientMousePosition() - TextOffset;
		return GetCharacterIndex(p);
	}

	public void SelectWord(int pos)
	{
		int start = FindWordBreak(pos, -1);
		int end = FindWordBreak(pos, 1);
		SetSelection(start, end);
	}

	public void SelectLine(int pos)
	{
		int lineStart = GetLineStart(pos);
		int lineEnd = GetLineEnd(pos);
		SetSelection(lineStart, lineEnd);
	}

	public void SelectAll()
	{
		SetSelection(0, Text.Length + 1);
	}

	public void Cut()
	{
		Clipboard.SetText(GetSelection());
		ReplaceSelection("");
	}

	public void Copy()
	{
		Clipboard.SetText(GetSelection());
	}

	public void Paste()
	{
		string text = Clipboard.GetText();
		if (!string.IsNullOrEmpty(text))
		{
			ReplaceSelection(text);
		}
	}

	public void ClearUndo()
	{
		UndoList = null;
		RedoList = null;
	}

	public void UndoEnable()
	{
		if (AllowUndo && UndoList == null)
		{
			UndoList = new LinkedList<UndoStep>();
			RedoList = new LinkedList<UndoStep>();
		}
	}

	public void Undo()
	{
		if (UndoList != null && UndoList.Count != 0)
		{
			UndoStep value = UndoList.Last.Value;
			UndoList.RemoveLast();
			RedoList.AddLast(CreateUndoStep());
			SetText(value.Text, setsel: false, canundo: false);
			SetSelection(value.SelectionStart, value.SelectionEnd);
			SetCaretPos(value.CaretPos);
		}
	}

	public void Redo()
	{
		if (RedoList != null && RedoList.Count != 0)
		{
			UndoStep value = RedoList.Last.Value;
			RedoList.RemoveLast();
			UndoList.AddLast(CreateUndoStep());
			SetText(value.Text, setsel: false, canundo: false);
			SetSelection(value.SelectionStart, value.SelectionEnd);
			SetCaretPos(value.CaretPos);
		}
	}

	private void AddUndoStep()
	{
		if (UndoList != null)
		{
			while (UndoList.Count >= UndoCountMax)
			{
				UndoList.RemoveFirst();
			}
			UndoList.AddLast(CreateUndoStep());
			RedoList.Clear();
		}
	}

	private UndoStep CreateUndoStep()
	{
		return new UndoStep
		{
			Text = Text,
			SelectionStart = SelectionStart,
			SelectionEnd = SelectionEnd,
			CaretPos = CaretPos
		};
	}

	public void DuplicateLine()
	{
		if (Multiline)
		{
			SelectionStart = GetLineStart(CaretPos);
			SelectionEnd = GetLineEnd(CaretPos) + 1;
			string selection = GetSelection();
			SelectionStart = SelectionEnd;
			ReplaceSelection(selection);
			SetCaretPos(SelectionEnd - 1);
		}
	}

	public void DeleteLine()
	{
		if (Multiline)
		{
			SelectionStart = GetLineStart(CaretPos);
			SelectionEnd = GetLineEnd(CaretPos) + 1;
			ReplaceSelection("");
		}
	}

	public void DeleteWord(int dir)
	{
		int caretPos = CaretPos;
		int val = FindWordBreak(CaretPos, dir);
		SelectionStart = Math.Min(caretPos, val);
		SelectionEnd = Math.Max(caretPos, val);
		ReplaceSelection("");
	}

	public string GetSelection()
	{
		if (Text == null)
		{
			return "";
		}
		int num = Text.Length - 1;
		int num2 = Math.Max(0, Math.Min(num, SelectionStart));
		int num3 = Math.Max(0, Math.Min(num - num2 + 1, SelectionEnd - SelectionStart));
		if (num3 <= 0)
		{
			return "";
		}
		return Text.Substring(num2, num3);
	}

	public void ReplaceSelection(string str)
	{
		UndoEnable();
		if (!Multiline)
		{
			str = str.Replace("\n", "").Replace("\r", "");
		}
		int selection = SelectionStart + (str?.Length ?? 0);
		int selectionStart = SelectionStart;
		int selectionEnd = SelectionEnd;
		TextBuilder.Clear();
		TextBuilder.Append(Text, 0, Math.Min(Text.Length, Math.Max(0, selectionStart)));
		if (!string.IsNullOrEmpty(str))
		{
			if (NumbersOnly)
			{
				bool flag = false;
				foreach (char c in str)
				{
					if (!IsNumericInputOk(c, out var dec))
					{
						continue;
					}
					if (dec)
					{
						if (flag)
						{
							continue;
						}
						flag = true;
					}
					TextBuilder.Append(c);
				}
			}
			else
			{
				TextBuilder.Append(str);
			}
		}
		TextBuilder.Append(Text, selectionEnd, Math.Max(0, Text.Length - selectionEnd));
		SetText(TextBuilder.ToString(), setsel: false);
		SetSelection(selection);
	}

	public void NavigateCaret(int x, int y, bool addsel, bool fulwrd)
	{
		int num = ((CaretPos == SelectionStart) ? SelectionEnd : SelectionStart);
		int num2 = CaretPos;
		if (x != 0)
		{
			if (y != 0)
			{
				if (fulwrd)
				{
					num2 = ((x >= 0) ? (Text.Length + 1) : 0);
				}
				else
				{
					num2 = ((x > 0) ? GetLineEnd(CaretPos) : GetLineStart(CaretPos));
				}
			}
			else
			{
				num2 = ((!fulwrd) ? (CaretPos + x) : FindWordBreak(CaretPos, x));
			}
		}
		else if (y != 0)
		{
			Vector2 p = GetCharacterPos(CaretPos) + new Vector2(0f, (float)y * LineHeight);
			num2 = GetCharacterIndex(p);
		}
		if (num2 != CaretPos)
		{
			SetSelection(addsel ? num : num2, num2);
		}
	}

	public void SetSelection(int pos)
	{
		SetSelection(pos, pos);
	}

	public void SetSelection(int start, int end)
	{
		if (Font != null && Text != null && TextBuffer != null && TextInfoBuffer != null && TextLineInfos != null)
		{
			bool flag = end < start;
			if (flag)
			{
				BufferUtil.Swap(ref start, ref end);
			}
			int length = Text.Length;
			start = Math.Max(0, Math.Min(start, length));
			end = Math.Max(Math.Max(0, Math.Min(end, length)), start);
			SelectionStart = start;
			SelectionEnd = end;
			SetCaretPos(flag ? start : end);
			UpdateSelectionHighlight();
		}
	}

	public void SetCaretPos(int i)
	{
		Vector2 vector = GetCharacterPos(i) + TextOffset;
		Vector2 vector2 = new Vector2(1f, LineHeight);
		Caret.SetDesignPosition(vector.X, vector.Y);
		Caret.SetDesignSize(vector2.X, vector2.Y);
		CaretPos = i;
		FocusTimer = 0f;
		EnsureCaretInView();
	}

	private void EnsureCaretInView()
	{
		Vector2 vector = Caret.Position.XY();
		Vector2 vector2 = Caret.Size.XY();
		if (Multiline)
		{
			Vector2 vector3 = new Vector2(0f, 2f);
			ScrollBox?.ScrollIntoView(vector - vector3, vector + vector2 + vector3);
		}
		else if (ScrollArea != null)
		{
			float x = ScrollArea.Position.X;
			float num = vector.X + x;
			float num2 = num - Size.X + TextOffset.X;
			float num3 = num - TextOffset.X;
			float num4;
			if (num2 > 0f)
			{
				num4 = num2;
			}
			else
			{
				num4 = ((num3 < 0f) ? num3 : 0f);
			}
			ScrollArea.Position.X = Math.Min(0f, x - num4);
		}
	}

	private void UpdateSelectionHighlight()
	{
		if (SelectionStart == SelectionEnd)
		{
			if (Selection.Children != null && Selection.Children.Count > 0)
			{
				for (int i = 0; i < Selection.Children.Count; i++)
				{
					SelectionHighlightCache.Push(Selection.Children[i]);
				}
				Selection.ClearChildren();
			}
			return;
		}
		Vector2 characterPos = GetCharacterPos(SelectionStart);
		Vector2 characterPos2 = GetCharacterPos(SelectionEnd);
		int characterLine = GetCharacterLine(SelectionStart);
		int characterLine2 = GetCharacterLine(SelectionEnd);
		int num = 1 + Math.Max(0, characterLine2 - characterLine);
		int num2;
		for (num2 = Selection.Children?.Count ?? 0; num2 < num; num2 = Selection.Children.Count)
		{
			if (!SelectionHighlightCache.TryPop(out var result))
			{
				result = new UIControl();
			}
			result.DrawBacking = true;
			result.BackColour = new ColourF(SelectionColourSetting.GetVector4());
			Selection.Add(result);
		}
		while (num2 > num)
		{
			UIControl uIControl = Selection.Children.LastOrDefault();
			SelectionHighlightCache.Push(uIControl);
			Selection.Remove(uIControl);
			num2 = Selection.Children.Count;
		}
		int num3 = num - 1;
		for (int j = 0; j < num; j++)
		{
			UIControl uIControl2 = Selection.Children[j];
			int num4 = j + characterLine;
			float width = TextLineInfos[num4].Width;
			float y = LineHeight * (float)num4 + TextOffset.Y;
			float num5 = ((j == 0) ? characterPos.X : 0f) + TextOffset.X;
			float num6 = ((j == num3) ? characterPos2.X : width) + TextOffset.X;
			float x = Math.Max(2f, num6 - num5);
			uIControl2.SetDesignPosition(num5, y);
			uIControl2.SetDesignSize(x, LineHeight);
		}
	}

	private bool IsNumericInputOk(char c, out bool dec)
	{
		bool flag = char.IsNumber(c);
		dec = c == '.';
		if (flag)
		{
			return true;
		}
		if (dec)
		{
			if (NumberIntsOnly)
			{
				return false;
			}
			if (string.IsNullOrEmpty(Text))
			{
				return true;
			}
			for (int i = 0; i < Text.Length; i++)
			{
				if ((i < SelectionStart || i >= SelectionEnd) && Text[i] == '.')
				{
					return false;
				}
			}
			return true;
		}
		return false;
	}

	private int FindWordBreak(int pos, int dir)
	{
		int num = ((dir > 0) ? 1 : (-1));
		int num2 = pos - ((dir > 0) ? 1 : 0);
		int num3 = 0;
		while (true)
		{
			num2 += num;
			if (num2 < 0)
			{
				num2 = 0;
				break;
			}
			if (num2 >= Text.Length)
			{
				num2 = Text.Length;
				break;
			}
			if (char.IsWhiteSpace(Text[num2]))
			{
				if (dir > 0 != num3 > 0)
				{
					num2++;
				}
				break;
			}
			num3++;
		}
		return num2;
	}

	private int GetLineStart(int pos)
	{
		int characterLine = GetCharacterLine(pos);
		return TextLineInfos[characterLine].StartIndex;
	}

	private int GetLineEnd(int pos)
	{
		int characterLine = GetCharacterLine(pos);
		int num = ((characterLine != LineCount - 1) ? 1 : 0);
		return TextLineInfos[characterLine].EndIndex - num;
	}

	private void EnsureContextMenu()
	{
		if (ContextMenu == null)
		{
			ContextMenu = new TextContextMenu(this);
			Add(ContextMenu);
		}
	}

	private void ShowContextMenu()
	{
		EnsureContextMenu();
		ContextMenu?.ShowPopupUnderMouse();
	}

	public void ResizeToFitText(float minWidth = 0f, float maxWidth = 0f)
	{
		if (!Multiline && TextLineInfos != null && TextLineInfos.Length != 0)
		{
			float x = TextLineInfos[0].Width + TextOffset.X * 2f;
			x = MathF.Max(x, minWidth);
			if (maxWidth != 0f)
			{
				x = MathF.Min(x, maxWidth);
			}
			SetDesignSize(x, 20f);
			ScrollArea.Position.X = 0f;
			EnsureCaretInView();
		}
	}
}
