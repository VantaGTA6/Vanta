using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.UI;
using Vanta.Core.Utilities;

namespace Vanta.Core.Editor;

public class EditorMarkersDisplay : UIControl
{
	public class Marker : UIControl
	{
		public EditorMarkersDisplay Display;

		public Vector3 MarkerPos;

		public UIControl IconFill;

		public UIControl IconCenter;

		public UIControl IconOutline;

		public UIControl LabelBackground;

		public UIButton GoToButton;

		public UIButton CopyButton;

		public UIButton DelButton;

		public UIText Label;

		public UIText PosText;

		public string KeyText;

		public float TextWidth;

		public bool NeedsCleanup;

		public bool MarkerHovered;

		public bool MarkerSelected;

		public Colour DefaultColour = Colour.CornflowerBlue;

		public Colour HoveredColour = Colour.FromBgra(4286887423u);

		public Colour SelectedColour = Colour.FromBgra(4293980400u);

		public Colour SelectedHoveredColour = Colour.White;

		public Colour PinCenterColour = new Colour(0, 0, 0, 127);

		public Marker(EditorMarkersDisplay display, Vector3 pos, string label, string colourText, string keyText)
		{
			Display = display;
			MarkerPos = pos;
			KeyText = keyText;
			MouseCursor = InputMouseCursor.Hand;
			CanFocus = true;
			if (Colour.TryMakeColour(colourText, out var colour))
			{
				DefaultColour = colour;
				HoveredColour = DefaultColour + Colour.FromAbgr(538976288);
			}
			int iconSize = display.IconSize;
			SetDesignSize(iconSize, iconSize);
			IconFill = new UIControl();
			IconFill.DrawBacking = true;
			IconFill.BackColour = DefaultColour;
			IconFill.Texture = display.GetFillTexture();
			IconFill.TextureMode = UITextureMode.DistanceField;
			IconFill.SetDesignSize(iconSize, iconSize);
			Add(IconFill);
			IconCenter = new UIControl();
			IconCenter.DrawBacking = true;
			IconCenter.BackColour = PinCenterColour;
			IconCenter.Texture = display.GetCenterTexture();
			IconCenter.TextureMode = UITextureMode.DistanceField;
			IconCenter.SetDesignSize(iconSize, iconSize);
			Add(IconCenter);
			IconOutline = new UIControl();
			IconOutline.DrawBacking = true;
			IconOutline.BackColour = ColourF.Black;
			IconOutline.Texture = display.GetOutlineTexture();
			IconOutline.TextureMode = UITextureMode.DistanceField;
			IconOutline.SetDesignSize(iconSize, iconSize);
			Add(IconOutline);
			LabelBackground = new UIControl();
			LabelBackground.DrawBacking = true;
			LabelBackground.BackColour = new ColourF(0f, 0f, 0f, 0.8f);
			LabelBackground.SetDesignPosition(iconSize, -15f);
			LabelBackground.SetDesignSize(200f, 50f);
			LabelBackground.CanFocus = true;
			LabelBackground.Visible = false;
			Add(LabelBackground);
			GoToButton = new UIButton(UIIcons.GoButton.Default, UITextureMode.DistanceField);
			GoToButton.ToolTipText = "Go Here";
			GoToButton.SetDesignPosition(2f, 1f);
			GoToButton.OnClick += GoToButton_OnClick;
			LabelBackground.Add(GoToButton);
			CopyButton = new UIButton(UIIcons.CopyButton.Default, UITextureMode.DistanceField);
			CopyButton.ToolTipText = "Copy Position";
			CopyButton.SetDesignPosition(20f, 1f);
			CopyButton.OnClick += CopyButton_OnClick;
			LabelBackground.Add(CopyButton);
			DelButton = new UIButton(UIIcons.DeleteButton.Default, UITextureMode.DistanceField);
			DelButton.ToolTipText = "Delete Marker";
			DelButton.SetDesignPosition(25f, 1f);
			DelButton.OnClick += DelButton_OnClick;
			LabelBackground.Add(DelButton);
			if (!string.IsNullOrEmpty(label))
			{
				Label = new UIText(label, autosize: true);
				Label.TextShadow = true;
				Label.SetDesignPosition(iconSize + 1, -2f);
				Add(Label);
			}
			PosText = new UIText(FloatUtil.GetVector3String(pos), autosize: true);
			PosText.TextShadow = true;
			PosText.SetDesignPosition(iconSize + 1, (Label != null) ? 15 : 0);
			Add(PosText);
			TextWidth = MathF.Max(MathF.Max(Label?.Size.X ?? 0f, PosText.Size.X) + 2f, 60f);
			LabelBackground.SetDesignSize(TextWidth, LabelBackground.Size.Y);
			DelButton.SetDesignPosition(TextWidth - 15f, 1f);
			NeedsUpdate = false;
		}

		public void SetLabelVisible(bool visible)
		{
			if (Label != null)
			{
				Label.Visible = visible;
			}
			PosText.Visible = visible;
		}

		public void UpdatePositionAndVisible(in Vector3 camPos, in Matrix4x4 viewproj)
		{
			int iconSize = Display.IconSize;
			Vector3 size = Display.Size;
			Vector4 v = ((MarkerPos == camPos) ? Vector4.UnitW : viewproj.Multiply(new Vector4(MarkerPos - camPos, 1f)));
			Vector3 vector = (v.XYZ() / v.W * new Vector3(0.5f, -0.5f, 0f) + new Vector3(0.5f)) * size;
			Vector3 vector2 = new Vector3((float)iconSize * 0.5f, iconSize, 0f);
			Vector3 vector3 = vector - vector2;
			Vector3 vector4 = vector3 + new Vector3((float)iconSize + (PosText.Visible ? TextWidth : 0f), iconSize, 0f);
			Visible = vector4.X >= 0f && vector4.Y >= 0f && vector3.X <= size.X && vector3.Y <= size.Y && v.W >= 0f;
			if (Visible)
			{
				SetDesignPosition(vector3.X, vector3.Y);
			}
		}

		public void UpdateColours()
		{
			ref ColourF backColour = ref IconFill.BackColour;
			Colour colour;
			if (MarkerSelected && MarkerHovered)
			{
				colour = SelectedHoveredColour;
			}
			else if (MarkerSelected)
			{
				colour = SelectedColour;
			}
			else
			{
				colour = (MarkerHovered ? HoveredColour : DefaultColour);
			}
			backColour = colour;
			IconCenter.BackColour = (MarkerSelected ? DefaultColour : PinCenterColour);
			LabelBackground.Visible = MarkerSelected;
			NeedsUpdate = MarkerSelected;
			ClipMouse = !MarkerSelected;
		}

		public override void MouseDown(int button, int clicks)
		{
			base.MouseDown(button, clicks);
			Display.SetSelectedMarker(this);
		}

		private void GoToButton_OnClick(UIControl control, int button)
		{
			Display?.Editor?.CurrentPlayer?.TeleportTo(MarkerPos);
		}

		private void CopyButton_OnClick(UIControl control, int button)
		{
			Clipboard.SetText(FloatUtil.GetVector3String(MarkerPos));
		}

		private void DelButton_OnClick(UIControl control, int button)
		{
			if (string.IsNullOrEmpty(KeyText))
			{
				return;
			}
			UIFieldTextEdit tb = Display?.Editor?.EditorUI?.Sidebar?.ViewPage?.MarkersField;
			if (tb == null)
			{
				return;
			}
			string text = tb.Text;
			if (string.IsNullOrEmpty(text))
			{
				return;
			}
			string[] array = text.Split('\n');
			StringBuilder stringBuilder = new StringBuilder();
			if (array != null)
			{
				int num = 0;
				string[] array2 = array;
				foreach (string text2 in array2)
				{
					if (!(text2?.Trim() == KeyText))
					{
						if (num > 0)
						{
							stringBuilder.Append("\n");
						}
						stringBuilder.Append(text2);
						num++;
					}
				}
			}
			string newText = stringBuilder.ToString();
			Canvas?.Invoke(() =>
			{
				tb.Text = newText;
			});
		}
	}

	public EditorScene Editor;

	public List<Marker> Markers = new List<Marker>();

	private Dictionary<string, Marker> MarkersDict = new Dictionary<string, Marker>();

	private Vector3 CamPos;

	private Matrix4x4 ViewProj = Matrix4x4.Identity;

	private bool LabelsVisible;

	private Texture FillTexture;

	private Texture CenterTexture;

	private Texture OutlineTexture;

	public int IconSize = 32;

	public Marker HoveredMarker;

	public Marker SelectedMarker;

	public EditorMarkersDisplay(EditorScene editor)
	{
		Editor = editor;
		SetDesignSize(1920f, 1080f);
		Anchor = UIAnchor.All;
		NeedsRenderSync = true;
	}

	public void SetMarkersVisible(bool visible)
	{
		Visible = visible;
	}

	public void SetLabelsVisible(bool visible)
	{
		LabelsVisible = visible;
		foreach (Marker marker in Markers)
		{
			marker?.SetLabelVisible(visible || marker.MarkerSelected);
		}
	}

	public void UpdateMarkers(string markersText)
	{
		foreach (Marker marker in Markers)
		{
			marker.NeedsCleanup = true;
		}
		StringSplitOptions options = StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries;
		string[] array = markersText?.Split('\n', options);
		if (array != null)
		{
			string[] array2 = array;
			foreach (string text in array2)
			{
				if (MarkersDict.TryGetValue(text, out var value))
				{
					value.NeedsCleanup = false;
					continue;
				}
				string[] array3 = text.Split(',', options);
				float x = ((array3.Length != 0) ? FloatUtil.Parse(array3[0]) : 0f);
				float y = ((array3.Length > 1) ? FloatUtil.Parse(array3[1]) : 0f);
				float z = ((array3.Length > 2) ? FloatUtil.Parse(array3[2]) : 0f);
				string label = ((array3.Length > 3) ? array3[3] : "");
				string colourText = ((array3.Length > 4) ? array3[4] : "");
				value = new Marker(this, new Vector3(x, y, z), label, colourText, text);
				value.UpdatePositionAndVisible(in CamPos, in ViewProj);
				value.SetLabelVisible(LabelsVisible);
				MarkersDict[text] = value;
				Add(value);
			}
		}
		foreach (Marker marker2 in Markers)
		{
			if (marker2.NeedsCleanup)
			{
				MarkersDict.Remove(marker2.KeyText);
				Remove(marker2);
			}
		}
		Markers.Clear();
		foreach (KeyValuePair<string, Marker> item in MarkersDict)
		{
			Markers.Add(item.Value);
		}
		SetHoveredMarker(null);
		SetSelectedMarker(null);
	}

	public void SetHoveredMarker(Marker marker)
	{
		if (HoveredMarker != null)
		{
			HoveredMarker.MarkerHovered = false;
			HoveredMarker.UpdateColours();
		}
		HoveredMarker = marker;
		if (marker != null)
		{
			marker.MarkerHovered = true;
			marker.UpdateColours();
		}
	}

	public void SetSelectedMarker(Marker marker)
	{
		if (SelectedMarker != null)
		{
			SelectedMarker.MarkerSelected = false;
			SelectedMarker.UpdateColours();
			SelectedMarker.SetLabelVisible(LabelsVisible);
		}
		if (SelectedMarker == marker)
		{
			SelectedMarker = null;
			return;
		}
		SelectedMarker = marker;
		if (marker != null)
		{
			marker.MarkerSelected = true;
			marker.UpdateColours();
			marker.SetLabelVisible(visible: true);
			marker.BringToFront();
			Markers.Remove(marker);
			Markers.Add(marker);
		}
	}

	public override void RenderThreadSync()
	{
		base.RenderThreadSync();
		EditorScene editor = Editor;
		if (editor == null || !Visible || Markers.Count == 0)
		{
			return;
		}
		Camera camera = editor?.SceneMan?.Camera;
		if (camera == null)
		{
			return;
		}
		Vector3 camPos = camera.Position;
		Matrix4x4 viewproj = (ViewProj = camera.ViewProjMatrix);
		CamPos = camPos;
		if (HoveredMarker != null && !HoveredMarker.Hovered)
		{
			SetHoveredMarker(null);
		}
		foreach (Marker marker in Markers)
		{
			marker.UpdatePositionAndVisible(in camPos, in viewproj);
			if (marker.Visible && marker.Hovered && marker != HoveredMarker)
			{
				SetHoveredMarker(marker);
			}
		}
	}

	public Texture GetFillTexture()
	{
		if (FillTexture == null)
		{
			FillTexture = new UIIcons.MarkerPin(fill: true, pincenter: false, (ushort)IconSize);
		}
		return FillTexture;
	}

	public Texture GetCenterTexture()
	{
		if (CenterTexture == null)
		{
			CenterTexture = new UIIcons.MarkerPin(fill: false, pincenter: true, (ushort)IconSize);
		}
		return CenterTexture;
	}

	public Texture GetOutlineTexture()
	{
		if (OutlineTexture == null)
		{
			OutlineTexture = new UIIcons.MarkerPin(fill: false, pincenter: false, (ushort)IconSize);
		}
		return OutlineTexture;
	}
}
