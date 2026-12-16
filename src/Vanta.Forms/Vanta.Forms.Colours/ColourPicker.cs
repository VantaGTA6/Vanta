using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Forms.Colours;

public class ColourPicker : UserControl
{
	private enum ColourComponent
	{
		H,
		S,
		V,
		R,
		G,
		B,
		A,
		Hex,
		None
	}

	private Colour OldColour = Colour.Black;

	private Colour Colour = Colour.Black;

	private ColourComponent ColourMode;

	private Bitmap MainGradient;

	private Bitmap SideGradient;

	private int HVal;

	private int SVal;

	private int VVal;

	private int RVal;

	private int GVal;

	private int BVal;

	private int AVal = 255;

	private const float Deg255 = 1.4117647f;

	private const float Hun255 = 100f / 255f;

	private const float One255 = 1f / 255f;

	private const float One100 = 0.01f;

	private bool UpdatingTextboxes;

	private float CircleThickness = 1f;

	private float CircleRadius = 5.8f;

	private int CircleBox = 13;

	private int CircleOffset = 6;

	private const float CircleH = 17f / 24f;

	private const float CircleSV = 2.55f;

	private Bitmap CircleBlack;

	private Bitmap CircleWhite;

	private int SliderBox = 13;

	private int SliderOffset = 6;

	private Bitmap SliderL;

	private Bitmap SliderR;

	private bool MainDrag;

	private bool SideDrag;

	private Colour[] CustomColours;

	private Colour[] RecentColours;

	private static Colour[] DefaultColours = new Colour[24]
	{
		new Colour(255, 0, 0, 255),
		new Colour(255, 255, 0, 255),
		new Colour(0, 255, 0, 255),
		new Colour(0, 255, 255, 255),
		new Colour(0, 0, 255, 255),
		new Colour(255, 0, 255, 255),
		new Colour(255, 255, 255, 255),
		new Colour(191, 191, 191, 255),
		new Colour(127, 127, 127, 255),
		new Colour(63, 63, 63, 255),
		new Colour(31, 31, 31, 255),
		new Colour(0, 0, 0, 255),
		new Colour(255, 255, 255, 255),
		new Colour(238, 238, 238, 255),
		new Colour(221, 221, 221, 255),
		new Colour(204, 204, 204, 255),
		new Colour(187, 187, 187, 255),
		new Colour(170, 170, 170, 255),
		new Colour(153, 153, 153, 255),
		new Colour(136, 136, 136, 255),
		new Colour(119, 119, 119, 255),
		new Colour(102, 102, 102, 255),
		new Colour(85, 85, 85, 255),
		new Colour(68, 68, 68, 255)
	};

	private static Setting CustomColoursSetting = Settings.Register("ColourPicker.CustomColours", SettingType.String, "");

	private static Setting RecentColoursSetting = Settings.Register("ColourPicker.RecentColours", SettingType.String, "");

	private IContainer components;

	private RadioButton HRadio;

	private TextBox HTextBox;

	private Label HLabel;

	private Label SLabel;

	private TextBox STextBox;

	private RadioButton SRadio;

	private Label VLabel;

	private TextBox VTextBox;

	private RadioButton VRadio;

	private TextBox RTextBox;

	private RadioButton RRadio;

	private TextBox GTextBox;

	private RadioButton GRadio;

	private TextBox BTextBox;

	private RadioButton BRadio;

	private TextBox HexTextBox;

	private Label HexLabel;

	private TextBox ATextBox;

	private RadioButton ARadio;

	private Label NewLabel;

	private Label OldLabel;

	private Label PaletteLabel;

	private Timer UpdateTimer;

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
	public Colour SelectedColour
	{
		get
		{
			return Colour;
		}
		set
		{
			SetColour(value, updateTextbox: true, origVal: true);
		}
	}

	public ColourPicker()
	{
		InitializeComponent();
		InitPaletteColours();
		InitBitmaps();
		UpdateGradients();
		Disposed += ColourPicker_Disposed;
	}

	private void InitBitmaps()
	{
		MainGradient = new Bitmap(256, 256);
		SideGradient = new Bitmap(20, 256);
		CircleBlack = CreateCircleBitmap(Colour.Black);
		CircleWhite = CreateCircleBitmap(Colour.White);
		SliderL = CreateSliderBitmap(dirL: true);
		SliderR = CreateSliderBitmap(dirL: false);
	}

	private void DisposeBitmaps()
	{
		MainGradient?.Dispose();
		MainGradient = null;
		SideGradient?.Dispose();
		SideGradient = null;
		CircleBlack?.Dispose();
		CircleBlack = null;
		CircleWhite?.Dispose();
		CircleWhite = null;
		SliderL?.Dispose();
		SliderL = null;
		SliderR?.Dispose();
		SliderR = null;
	}

	private Bitmap CreateCircleBitmap(Colour colour)
	{
		Colour colour2 = colour;
		Bitmap bitmap = new Bitmap(CircleBox, CircleBox);
		Vector2 vector = new Vector2(CircleOffset);
		for (int i = 0; i < CircleBox; i++)
		{
			for (int j = 0; j < CircleBox; j++)
			{
				float num = Math.Abs((new Vector2(j, i) - vector).Length() - CircleRadius) / CircleThickness;
				float component = FloatUtil.Saturate(1f - num);
				bitmap.SetPixel(j, i, Color.FromArgb(Colour.ToByte(component), colour2.R, colour2.G, colour2.B));
			}
		}
		return bitmap;
	}

	private Bitmap CreateSliderBitmap(bool dirL)
	{
		float num = 0.9f;
		Vector2 p = new Vector2(1.5f, 1.5f);
		Vector2 p2 = new Vector2(1.5f, (float)SliderBox - 2.5f);
		Vector2 p3 = new Vector2((float)SliderBox - 1f, (float)SliderBox * 0.5f - 0.5f);
		Bitmap bitmap = new Bitmap(SliderBox, SliderBox);
		for (int i = 0; i < SliderBox; i++)
		{
			for (int j = 0; j < SliderBox; j++)
			{
				Vector2 s = new Vector2(j, i);
				float val = LineMath.DistanceFieldTest(in s, in p, in p2, out var winding);
				float val2 = LineMath.DistanceFieldTest(in s, in p2, in p3, out var winding2);
				float num2 = Math.Min(val2: LineMath.DistanceFieldTest(in s, in p3, in p, out var winding3), val1: Math.Min(val, val2));
				ColourF start = ((((winding + winding2 + winding3 != 0) ? num2 : (0f - num2)) > 0f) ? ColourF.White : new ColourF(0));
				float num3 = FloatUtil.Saturate(1f - num2 * num);
				ColourF end = new ColourF(0f, 0f, 0f, num3);
				Colour colour = new Colour(ColourF.Lerp(start, end, num3));
				int x = (dirL ? j : (SliderBox - j - 1));
				bitmap.SetPixel(x, i, Color.FromArgb(colour.A, colour.R, colour.G, colour.B));
			}
		}
		return bitmap;
	}

	private Colour[] GetColoursSetting(Setting s)
	{
		string text = s.GetString();
		if (string.IsNullOrEmpty(text))
		{
			return null;
		}
		string[] array = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		List<Colour> list = new List<Colour>();
		string[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			Colour colour = Colour.FromHexString(array2[i]);
			if (colour != default(Colour))
			{
				list.Add(colour);
			}
		}
		if (list.Count == 0)
		{
			return null;
		}
		return list.ToArray();
	}

	private void SetColoursSetting(Setting s, Colour[] colours)
	{
		if (colours == null || colours.Length == 0)
		{
			s.Set("");
			return;
		}
		StringBuilder stringBuilder = new StringBuilder();
		foreach (Colour colour in colours)
		{
			stringBuilder.Append(colour.ToHexString());
			stringBuilder.Append(" ");
		}
		string value = stringBuilder.ToString();
		s.Set(value);
	}

	private void InitPaletteColours()
	{
		Colour[] coloursSetting = GetColoursSetting(CustomColoursSetting);
		Colour[] coloursSetting2 = GetColoursSetting(RecentColoursSetting);
		CustomColours = new Colour[12];
		RecentColours = new Colour[12];
		for (int i = 0; i < 12; i++)
		{
			CustomColours[i] = ((coloursSetting != null && i < coloursSetting.Length) ? coloursSetting[i] : DefaultColours[i]);
			RecentColours[i] = ((coloursSetting2 != null && i < coloursSetting2.Length) ? coloursSetting2[i] : DefaultColours[i + 12]);
		}
	}

	private void UpdateCustomColour(int i)
	{
		if (i >= 0 && i <= 11)
		{
			CustomColours[i] = Colour;
			SetColoursSetting(CustomColoursSetting, CustomColours);
			Invalidate();
		}
	}

	private void UpdateRecentColour(int i)
	{
		if (i >= 0 && i <= 11)
		{
			RecentColours[i] = Colour;
			SetColoursSetting(RecentColoursSetting, RecentColours);
			Invalidate();
		}
	}

	public void SaveRecentColour()
	{
		if (RecentColours == null || Colour == OldColour)
		{
			return;
		}
		Colour[] recentColours = RecentColours;
		for (int i = 0; i < recentColours.Length; i++)
		{
			if (recentColours[i] == Colour)
			{
				return;
			}
		}
		for (int num = RecentColours.Length - 1; num > 0; num--)
		{
			RecentColours[num] = RecentColours[num - 1];
		}
		RecentColours[0] = Colour;
		SetColoursSetting(RecentColoursSetting, RecentColours);
	}

	private void SetColourMode(ColourComponent m)
	{
		ColourMode = m;
		UpdateGradients();
	}

	private void SetColourComponentEvent(ColourComponent c, string str)
	{
		if (!UpdatingTextboxes)
		{
			SetColourComponent(c, str, updateTextbox: false);
		}
	}

	private void SetColourComponent(ColourComponent c, string str, bool updateTextbox)
	{
		int.TryParse(str, out var result);
		SetColourComponent(c, result, updateTextbox);
	}

	private void SetColourComponent(ColourComponent c, int v, bool updateTextbox)
	{
		switch (c)
		{
		case ColourComponent.H:
			HVal = v;
			break;
		case ColourComponent.S:
			SVal = v;
			break;
		case ColourComponent.V:
			VVal = v;
			break;
		case ColourComponent.R:
			RVal = v;
			break;
		case ColourComponent.G:
			GVal = v;
			break;
		case ColourComponent.B:
			BVal = v;
			break;
		case ColourComponent.A:
			AVal = v;
			break;
		}
		if ((uint)c <= 2u)
		{
			Colour = Colour.FromHSB(HVal, (float)SVal * 0.01f, (float)VVal * 0.01f, AVal);
			RVal = Colour.R;
			GVal = Colour.G;
			BVal = Colour.B;
		}
		else
		{
			Colour = new Colour(RVal, GVal, BVal, AVal);
			Vector3 vector = Colour.ToHSB();
			HVal = (int)vector.X;
			SVal = (int)(vector.Y * 100f);
			VVal = (int)(vector.Z * 100f);
		}
		UpdateGradients();
		UpdateTextboxes(updateTextbox ? ColourComponent.None : c);
	}

	private void SetColour(Colour c, bool updateTextbox = true, bool origVal = false)
	{
		Colour = c;
		if (origVal)
		{
			OldColour = c;
		}
		Vector3 vector = Colour.ToHSB();
		HVal = (int)vector.X;
		SVal = (int)(vector.Y * 100f);
		VVal = (int)(vector.Z * 100f);
		RVal = c.R;
		GVal = c.G;
		BVal = c.B;
		AVal = c.A;
		UpdateGradients();
		if (updateTextbox)
		{
			UpdateTextboxes(ColourComponent.None);
		}
	}

	private void SetMainColour(int x, int y)
	{
		x -= 16;
		y -= 16;
		y = 255 - y;
		if (x < 0)
		{
			x = 0;
		}
		if (y < 0)
		{
			y = 0;
		}
		if (x > 255)
		{
			x = 255;
		}
		if (y > 255)
		{
			y = 255;
		}
		Colour mainColour = GetMainColour(x, y);
		Vector3 vector = mainColour.ToHSB();
		Colour = mainColour;
		switch (ColourMode)
		{
		case ColourComponent.H:
			SVal = (int)MathF.Round((float)x * (100f / 255f));
			VVal = (int)MathF.Round((float)y * (100f / 255f));
			break;
		case ColourComponent.S:
			HVal = (int)MathF.Round((float)x * 1.4117647f);
			VVal = (int)MathF.Round((float)y * (100f / 255f));
			break;
		case ColourComponent.V:
			HVal = (int)MathF.Round((float)x * 1.4117647f);
			SVal = (int)MathF.Round((float)y * (100f / 255f));
			break;
		default:
			HVal = (int)vector.X;
			SVal = (int)(vector.Y * 100f);
			VVal = (int)(vector.Z * 100f);
			break;
		}
		RVal = mainColour.R;
		GVal = mainColour.G;
		BVal = mainColour.B;
		AVal = mainColour.A;
		UpdateGradients();
		UpdateTextboxes(ColourComponent.None);
	}

	private void SetSideColour(int x, int y)
	{
		x -= 16;
		y -= 16;
		y = 255 - y;
		if (y < 0)
		{
			y = 0;
		}
		if (y > 255)
		{
			y = 255;
		}
		Colour sideColour = GetSideColour(x, y, preview: false);
		Vector3 vector = sideColour.ToHSB();
		Colour = sideColour;
		switch (ColourMode)
		{
		case ColourComponent.H:
			HVal = (int)MathF.Round((float)y * 1.4117647f);
			break;
		case ColourComponent.S:
			SVal = (int)MathF.Round((float)y * (100f / 255f));
			break;
		case ColourComponent.V:
			VVal = (int)MathF.Round((float)y * (100f / 255f));
			break;
		default:
			HVal = (int)vector.X;
			SVal = (int)(vector.Y * 100f);
			VVal = (int)(vector.Z * 100f);
			break;
		}
		RVal = sideColour.R;
		GVal = sideColour.G;
		BVal = sideColour.B;
		AVal = sideColour.A;
		UpdateGradients();
		UpdateTextboxes(ColourComponent.None);
	}

	private void UpdateTextboxes(ColourComponent ignore)
	{
		UpdatingTextboxes = true;
		if (ignore != ColourComponent.H)
		{
			HTextBox.Text = HVal.ToString();
		}
		if (ignore != ColourComponent.S)
		{
			STextBox.Text = SVal.ToString();
		}
		if (ignore != ColourComponent.V)
		{
			VTextBox.Text = VVal.ToString();
		}
		if (ignore != ColourComponent.R)
		{
			RTextBox.Text = RVal.ToString();
		}
		if (ignore != ColourComponent.G)
		{
			GTextBox.Text = GVal.ToString();
		}
		if (ignore != ColourComponent.B)
		{
			BTextBox.Text = BVal.ToString();
		}
		if (ignore != ColourComponent.A)
		{
			ATextBox.Text = AVal.ToString();
		}
		if (ignore != ColourComponent.Hex)
		{
			HexTextBox.Text = Colour.ToHexRGBString();
		}
		UpdatingTextboxes = false;
	}

	private void UpdateGradients()
	{
		if (MainDrag || SideDrag)
		{
			UpdateTimer.Enabled = true;
			Invalidate();
		}
		else
		{
			UpdateGradientsProc();
		}
	}

	private void UpdateGradientsProc()
	{
		byte[] array = new byte[262144];
		byte[] array2 = new byte[20480];
		for (int i = 0; i < 256; i++)
		{
			int y = 255 - i;
			for (int j = 0; j < 256; j++)
			{
				Colour mainColour = GetMainColour(j, y);
				int num = (i * 256 + j) * 4;
				array[num] = mainColour.B;
				array[num + 1] = mainColour.G;
				array[num + 2] = mainColour.R;
				array[num + 3] = mainColour.A;
			}
			for (int k = 0; k < 20; k++)
			{
				Colour sideColour = GetSideColour(k, y, preview: true);
				int num2 = (i * 20 + k) * 4;
				array2[num2] = sideColour.B;
				array2[num2 + 1] = sideColour.G;
				array2[num2 + 2] = sideColour.R;
				array2[num2 + 3] = sideColour.A;
			}
		}
		BitmapData bitmapData = MainGradient.LockBits(new Rectangle(0, 0, 256, 256), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
		nint scan = bitmapData.Scan0;
		Marshal.Copy(array, 0, scan, array.Length);
		MainGradient.UnlockBits(bitmapData);
		BitmapData bitmapData2 = SideGradient.LockBits(new Rectangle(0, 0, 20, 256), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
		nint scan2 = bitmapData2.Scan0;
		Marshal.Copy(array2, 0, scan2, array2.Length);
		SideGradient.UnlockBits(bitmapData2);
		Invalidate();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private Colour GetMainColour(int x, int y)
	{
		return ColourMode switch
		{
			ColourComponent.H => Colour.FromHSB(HVal, (float)x * (1f / 255f), (float)y * (1f / 255f), AVal), 
			ColourComponent.S => Colour.FromHSB((float)x * 1.4117647f, (float)SVal * 0.01f, (float)y * (1f / 255f), AVal), 
			ColourComponent.V => Colour.FromHSB((float)x * 1.4117647f, (float)y * (1f / 255f), (float)VVal * 0.01f, AVal), 
			ColourComponent.R => new Colour(RVal, x, y, AVal), 
			ColourComponent.G => new Colour(x, GVal, y, AVal), 
			ColourComponent.B => new Colour(x, y, BVal, AVal), 
			ColourComponent.A => new Colour(RVal, GVal, BVal, y), 
			_ => new Colour(x, y, 0, AVal), 
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private Colour GetSideColour(int x, int y, bool preview)
	{
		switch (ColourMode)
		{
		case ColourComponent.H:
			if (!preview)
			{
				return Colour.FromHSB((float)y * 1.4117647f, (float)SVal * 0.01f, (float)VVal * 0.01f, AVal);
			}
			return Colour.FromHSB((float)y * 1.4117647f, 1f, 1f, AVal);
		case ColourComponent.S:
			return Colour.FromHSB(HVal, (float)y * (1f / 255f), (float)VVal * 0.01f, AVal);
		case ColourComponent.V:
			return Colour.FromHSB(HVal, (float)SVal * 0.01f, (float)y * (1f / 255f), AVal);
		case ColourComponent.R:
			return new Colour(y, GVal, BVal, AVal);
		case ColourComponent.G:
			return new Colour(RVal, y, BVal, AVal);
		case ColourComponent.B:
			return new Colour(RVal, GVal, y, AVal);
		case ColourComponent.A:
			return new Colour(RVal, GVal, BVal, y);
		default:
			return new Colour(x, y, 0, AVal);
		}
	}

	private int GetCircleX()
	{
		return ColourMode switch
		{
			ColourComponent.H => (int)MathF.Round((float)SVal * 2.55f), 
			ColourComponent.S => (int)MathF.Round((float)HVal * (17f / 24f)), 
			ColourComponent.V => (int)MathF.Round((float)HVal * (17f / 24f)), 
			ColourComponent.R => GVal, 
			ColourComponent.G => RVal, 
			ColourComponent.B => RVal, 
			ColourComponent.A => 0, 
			_ => RVal, 
		};
	}

	private int GetCircleY()
	{
		return ColourMode switch
		{
			ColourComponent.H => (int)MathF.Round((float)VVal * 2.55f), 
			ColourComponent.S => (int)MathF.Round((float)VVal * 2.55f), 
			ColourComponent.V => (int)MathF.Round((float)SVal * 2.55f), 
			ColourComponent.R => BVal, 
			ColourComponent.G => BVal, 
			ColourComponent.B => GVal, 
			ColourComponent.A => AVal, 
			_ => GVal, 
		};
	}

	private int GetSliderY()
	{
		return ColourMode switch
		{
			ColourComponent.H => (int)MathF.Round((float)HVal * (17f / 24f)), 
			ColourComponent.S => (int)MathF.Round((float)SVal * 2.55f), 
			ColourComponent.V => (int)MathF.Round((float)VVal * 2.55f), 
			ColourComponent.R => RVal, 
			ColourComponent.G => GVal, 
			ColourComponent.B => BVal, 
			ColourComponent.A => AVal, 
			_ => RVal, 
		};
	}

	private bool InMainImage(int x, int y)
	{
		if (x < 16)
		{
			return false;
		}
		if (y < 16)
		{
			return false;
		}
		if (x > 271)
		{
			return false;
		}
		if (y > 271)
		{
			return false;
		}
		return true;
	}

	private bool InSideImage(int x, int y)
	{
		if (x < 280)
		{
			return false;
		}
		if (y < 16)
		{
			return false;
		}
		if (x > 320)
		{
			return false;
		}
		if (y > 271)
		{
			return false;
		}
		return true;
	}

	private int GetCustomColourIndex(int x, int y)
	{
		if (y < 296)
		{
			return -1;
		}
		if (y > 319)
		{
			return -1;
		}
		int num = x - 130;
		if (num < 0)
		{
			return -1;
		}
		int num2 = num / 26;
		if (num2 > 11)
		{
			return -1;
		}
		if (num - num2 * 26 > 23)
		{
			return -1;
		}
		return num2;
	}

	private int GetRecentColourIndex(int x, int y)
	{
		if (y < 322)
		{
			return -1;
		}
		if (y > 345)
		{
			return -1;
		}
		int num = x - 130;
		if (num < 0)
		{
			return -1;
		}
		int num2 = num / 26;
		if (num2 > 11)
		{
			return -1;
		}
		if (num - num2 * 26 > 23)
		{
			return -1;
		}
		return num2;
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);
		if (MainGradient == null)
		{
			return;
		}
		Graphics graphics = e.Graphics;
		graphics.DrawImage(MainGradient, 16, 16);
		graphics.DrawImage(SideGradient, 290, 16);
		Bitmap image = ((VVal >= 80) ? CircleBlack : CircleWhite);
		int x = 16 + GetCircleX() - CircleOffset;
		int y = 16 - GetCircleY() - CircleOffset + 255;
		graphics.SetClip(new Rectangle(16, 16, 256, 256));
		graphics.DrawImage(image, x, y);
		graphics.ResetClip();
		int y2 = 16 - GetSliderY() - SliderOffset + 255;
		int x2 = 290 - SliderBox;
		int x3 = 310;
		graphics.DrawImage(SliderL, x2, y2);
		graphics.DrawImage(SliderR, x3, y2);
		using SolidBrush brush = new SolidBrush(Color.FromArgb(OldColour.A, OldColour.R, OldColour.G, OldColour.B));
		using SolidBrush brush2 = new SolidBrush(Color.FromArgb(Colour.A, Colour.R, Colour.G, Colour.B));
		graphics.FillRectangle(brush2, 16, 296, 50, 50);
		graphics.FillRectangle(brush, 66, 296, 50, 50);
		for (int i = 0; i < 2; i++)
		{
			Colour[] array = ((i == 0) ? CustomColours : RecentColours);
			for (int j = 0; j < 12; j++)
			{
				Colour colour = ((array != null && j < array.Length) ? array[j] : new Colour(0, 0, 0, 255));
				using SolidBrush brush3 = new SolidBrush(Color.FromArgb(colour.A, colour.R, colour.G, colour.B));
				graphics.FillRectangle(brush3, 130 + j * 26, 296 + i * 26, 24, 24);
			}
		}
	}

	private void HRadio_CheckedChanged(object sender, EventArgs e)
	{
		if (HRadio.Checked)
		{
			SetColourMode(ColourComponent.H);
		}
	}

	private void SRadio_CheckedChanged(object sender, EventArgs e)
	{
		if (SRadio.Checked)
		{
			SetColourMode(ColourComponent.S);
		}
	}

	private void VRadio_CheckedChanged(object sender, EventArgs e)
	{
		if (VRadio.Checked)
		{
			SetColourMode(ColourComponent.V);
		}
	}

	private void RRadio_CheckedChanged(object sender, EventArgs e)
	{
		if (RRadio.Checked)
		{
			SetColourMode(ColourComponent.R);
		}
	}

	private void GRadio_CheckedChanged(object sender, EventArgs e)
	{
		if (GRadio.Checked)
		{
			SetColourMode(ColourComponent.G);
		}
	}

	private void BRadio_CheckedChanged(object sender, EventArgs e)
	{
		if (BRadio.Checked)
		{
			SetColourMode(ColourComponent.B);
		}
	}

	private void ARadio_CheckedChanged(object sender, EventArgs e)
	{
		if (ARadio.Checked)
		{
			SetColourMode(ColourComponent.A);
		}
	}

	private void HTextBox_TextChanged(object sender, EventArgs e)
	{
		SetColourComponentEvent(ColourComponent.H, HTextBox.Text);
	}

	private void STextBox_TextChanged(object sender, EventArgs e)
	{
		SetColourComponentEvent(ColourComponent.S, STextBox.Text);
	}

	private void VTextBox_TextChanged(object sender, EventArgs e)
	{
		SetColourComponentEvent(ColourComponent.V, VTextBox.Text);
	}

	private void RTextBox_TextChanged(object sender, EventArgs e)
	{
		SetColourComponentEvent(ColourComponent.R, RTextBox.Text);
	}

	private void GTextBox_TextChanged(object sender, EventArgs e)
	{
		SetColourComponentEvent(ColourComponent.G, GTextBox.Text);
	}

	private void BTextBox_TextChanged(object sender, EventArgs e)
	{
		SetColourComponentEvent(ColourComponent.B, BTextBox.Text);
	}

	private void ATextBox_TextChanged(object sender, EventArgs e)
	{
		SetColourComponentEvent(ColourComponent.A, ATextBox.Text);
	}

	private void HexTextBox_TextChanged(object sender, EventArgs e)
	{
		if (!UpdatingTextboxes)
		{
			Colour c = Colour.FromHexRGBString(HexTextBox.Text);
			SetColour(c, updateTextbox: false);
			UpdateTextboxes(ColourComponent.Hex);
		}
	}

	private void UpdateTimer_Tick(object sender, EventArgs e)
	{
		UpdateTimer.Enabled = false;
		UpdateGradientsProc();
	}

	private void ColourPicker_MouseDown(object sender, MouseEventArgs e)
	{
		if (InMainImage(e.X, e.Y))
		{
			SetMainColour(e.X, e.Y);
			MainDrag = true;
			return;
		}
		if (InSideImage(e.X, e.Y))
		{
			SetSideColour(e.X, e.Y);
			SideDrag = true;
			return;
		}
		int customColourIndex = GetCustomColourIndex(e.X, e.Y);
		int recentColourIndex = GetRecentColourIndex(e.X, e.Y);
		if (customColourIndex != -1)
		{
			if (e.Button == MouseButtons.Right)
			{
				UpdateCustomColour(customColourIndex);
			}
			else
			{
				SetColour(CustomColours[customColourIndex]);
			}
		}
		else if (recentColourIndex != -1)
		{
			if (e.Button == MouseButtons.Right)
			{
				UpdateRecentColour(recentColourIndex);
			}
			else
			{
				SetColour(RecentColours[recentColourIndex]);
			}
		}
	}

	private void ColourPicker_MouseUp(object sender, MouseEventArgs e)
	{
		if (MainDrag)
		{
			SetMainColour(e.X, e.Y);
		}
		else if (SideDrag)
		{
			SetSideColour(e.X, e.Y);
		}
		MainDrag = false;
		SideDrag = false;
	}

	private void ColourPicker_MouseMove(object sender, MouseEventArgs e)
	{
		if (MainDrag)
		{
			SetMainColour(e.X, e.Y);
		}
		else if (SideDrag)
		{
			SetSideColour(e.X, e.Y);
		}
	}

	private void ColourPicker_Disposed(object sender, EventArgs e)
	{
		DisposeBitmaps();
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing && components != null)
		{
			components.Dispose();
		}
		base.Dispose(disposing);
	}

	private void InitializeComponent()
	{
		this.components = new System.ComponentModel.Container();
		this.HRadio = new System.Windows.Forms.RadioButton();
		this.HTextBox = new System.Windows.Forms.TextBox();
		this.HLabel = new System.Windows.Forms.Label();
		this.SLabel = new System.Windows.Forms.Label();
		this.STextBox = new System.Windows.Forms.TextBox();
		this.SRadio = new System.Windows.Forms.RadioButton();
		this.VLabel = new System.Windows.Forms.Label();
		this.VTextBox = new System.Windows.Forms.TextBox();
		this.VRadio = new System.Windows.Forms.RadioButton();
		this.RTextBox = new System.Windows.Forms.TextBox();
		this.RRadio = new System.Windows.Forms.RadioButton();
		this.GTextBox = new System.Windows.Forms.TextBox();
		this.GRadio = new System.Windows.Forms.RadioButton();
		this.BTextBox = new System.Windows.Forms.TextBox();
		this.BRadio = new System.Windows.Forms.RadioButton();
		this.HexTextBox = new System.Windows.Forms.TextBox();
		this.HexLabel = new System.Windows.Forms.Label();
		this.ATextBox = new System.Windows.Forms.TextBox();
		this.ARadio = new System.Windows.Forms.RadioButton();
		this.NewLabel = new System.Windows.Forms.Label();
		this.OldLabel = new System.Windows.Forms.Label();
		this.PaletteLabel = new System.Windows.Forms.Label();
		this.UpdateTimer = new System.Windows.Forms.Timer(this.components);
		base.SuspendLayout();
		this.HRadio.AutoSize = true;
		this.HRadio.Checked = true;
		this.HRadio.Location = new System.Drawing.Point(334, 39);
		this.HRadio.Name = "HRadio";
		this.HRadio.Size = new System.Drawing.Size(34, 19);
		this.HRadio.TabIndex = 0;
		this.HRadio.TabStop = true;
		this.HRadio.Text = "H";
		this.HRadio.UseVisualStyleBackColor = true;
		this.HRadio.CheckedChanged += new System.EventHandler(this.HRadio_CheckedChanged);
		this.HTextBox.Location = new System.Drawing.Point(372, 38);
		this.HTextBox.Name = "HTextBox";
		this.HTextBox.Size = new System.Drawing.Size(35, 23);
		this.HTextBox.TabIndex = 1;
		this.HTextBox.Text = "0";
		this.HTextBox.TextChanged += new System.EventHandler(this.HTextBox_TextChanged);
		this.HLabel.AutoSize = true;
		this.HLabel.Location = new System.Drawing.Point(410, 41);
		this.HLabel.Name = "HLabel";
		this.HLabel.Size = new System.Drawing.Size(12, 15);
		this.HLabel.TabIndex = 2;
		this.HLabel.Text = "°";
		this.SLabel.AutoSize = true;
		this.SLabel.Location = new System.Drawing.Point(410, 70);
		this.SLabel.Name = "SLabel";
		this.SLabel.Size = new System.Drawing.Size(17, 15);
		this.SLabel.TabIndex = 5;
		this.SLabel.Text = "%";
		this.STextBox.Location = new System.Drawing.Point(372, 67);
		this.STextBox.Name = "STextBox";
		this.STextBox.Size = new System.Drawing.Size(35, 23);
		this.STextBox.TabIndex = 4;
		this.STextBox.Text = "0";
		this.STextBox.TextChanged += new System.EventHandler(this.STextBox_TextChanged);
		this.SRadio.AutoSize = true;
		this.SRadio.Location = new System.Drawing.Point(334, 68);
		this.SRadio.Name = "SRadio";
		this.SRadio.Size = new System.Drawing.Size(31, 19);
		this.SRadio.TabIndex = 3;
		this.SRadio.Text = "S";
		this.SRadio.UseVisualStyleBackColor = true;
		this.SRadio.CheckedChanged += new System.EventHandler(this.SRadio_CheckedChanged);
		this.VLabel.AutoSize = true;
		this.VLabel.Location = new System.Drawing.Point(410, 99);
		this.VLabel.Name = "VLabel";
		this.VLabel.Size = new System.Drawing.Size(17, 15);
		this.VLabel.TabIndex = 8;
		this.VLabel.Text = "%";
		this.VTextBox.Location = new System.Drawing.Point(372, 96);
		this.VTextBox.Name = "VTextBox";
		this.VTextBox.Size = new System.Drawing.Size(35, 23);
		this.VTextBox.TabIndex = 7;
		this.VTextBox.Text = "0";
		this.VTextBox.TextChanged += new System.EventHandler(this.VTextBox_TextChanged);
		this.VRadio.AutoSize = true;
		this.VRadio.Location = new System.Drawing.Point(334, 97);
		this.VRadio.Name = "VRadio";
		this.VRadio.Size = new System.Drawing.Size(32, 19);
		this.VRadio.TabIndex = 6;
		this.VRadio.Text = "B";
		this.VRadio.UseVisualStyleBackColor = true;
		this.VRadio.CheckedChanged += new System.EventHandler(this.VRadio_CheckedChanged);
		this.RTextBox.Location = new System.Drawing.Point(372, 129);
		this.RTextBox.Name = "RTextBox";
		this.RTextBox.Size = new System.Drawing.Size(35, 23);
		this.RTextBox.TabIndex = 10;
		this.RTextBox.Text = "0";
		this.RTextBox.TextChanged += new System.EventHandler(this.RTextBox_TextChanged);
		this.RRadio.AutoSize = true;
		this.RRadio.Location = new System.Drawing.Point(334, 130);
		this.RRadio.Name = "RRadio";
		this.RRadio.Size = new System.Drawing.Size(32, 19);
		this.RRadio.TabIndex = 9;
		this.RRadio.Text = "R";
		this.RRadio.UseVisualStyleBackColor = true;
		this.RRadio.CheckedChanged += new System.EventHandler(this.RRadio_CheckedChanged);
		this.GTextBox.Location = new System.Drawing.Point(372, 158);
		this.GTextBox.Name = "GTextBox";
		this.GTextBox.Size = new System.Drawing.Size(35, 23);
		this.GTextBox.TabIndex = 12;
		this.GTextBox.Text = "0";
		this.GTextBox.TextChanged += new System.EventHandler(this.GTextBox_TextChanged);
		this.GRadio.AutoSize = true;
		this.GRadio.Location = new System.Drawing.Point(334, 159);
		this.GRadio.Name = "GRadio";
		this.GRadio.Size = new System.Drawing.Size(33, 19);
		this.GRadio.TabIndex = 11;
		this.GRadio.Text = "G";
		this.GRadio.UseVisualStyleBackColor = true;
		this.GRadio.CheckedChanged += new System.EventHandler(this.GRadio_CheckedChanged);
		this.BTextBox.Location = new System.Drawing.Point(372, 187);
		this.BTextBox.Name = "BTextBox";
		this.BTextBox.Size = new System.Drawing.Size(35, 23);
		this.BTextBox.TabIndex = 14;
		this.BTextBox.Text = "0";
		this.BTextBox.TextChanged += new System.EventHandler(this.BTextBox_TextChanged);
		this.BRadio.AutoSize = true;
		this.BRadio.Location = new System.Drawing.Point(334, 188);
		this.BRadio.Name = "BRadio";
		this.BRadio.Size = new System.Drawing.Size(32, 19);
		this.BRadio.TabIndex = 13;
		this.BRadio.Text = "B";
		this.BRadio.UseVisualStyleBackColor = true;
		this.BRadio.CheckedChanged += new System.EventHandler(this.BRadio_CheckedChanged);
		this.HexTextBox.Location = new System.Drawing.Point(372, 249);
		this.HexTextBox.Name = "HexTextBox";
		this.HexTextBox.Size = new System.Drawing.Size(58, 23);
		this.HexTextBox.TabIndex = 18;
		this.HexTextBox.Text = "000000";
		this.HexTextBox.TextChanged += new System.EventHandler(this.HexTextBox_TextChanged);
		this.HexLabel.AutoSize = true;
		this.HexLabel.Location = new System.Drawing.Point(350, 252);
		this.HexLabel.Name = "HexLabel";
		this.HexLabel.Size = new System.Drawing.Size(14, 15);
		this.HexLabel.TabIndex = 17;
		this.HexLabel.Text = "#";
		this.ATextBox.Location = new System.Drawing.Point(372, 216);
		this.ATextBox.Name = "ATextBox";
		this.ATextBox.Size = new System.Drawing.Size(35, 23);
		this.ATextBox.TabIndex = 16;
		this.ATextBox.Text = "255";
		this.ATextBox.TextChanged += new System.EventHandler(this.ATextBox_TextChanged);
		this.ARadio.AutoSize = true;
		this.ARadio.Location = new System.Drawing.Point(333, 217);
		this.ARadio.Name = "ARadio";
		this.ARadio.Size = new System.Drawing.Size(33, 19);
		this.ARadio.TabIndex = 15;
		this.ARadio.Text = "A";
		this.ARadio.UseVisualStyleBackColor = true;
		this.ARadio.CheckedChanged += new System.EventHandler(this.ARadio_CheckedChanged);
		this.NewLabel.AutoSize = true;
		this.NewLabel.Location = new System.Drawing.Point(24, 278);
		this.NewLabel.Name = "NewLabel";
		this.NewLabel.Size = new System.Drawing.Size(31, 15);
		this.NewLabel.TabIndex = 19;
		this.NewLabel.Text = "New";
		this.OldLabel.AutoSize = true;
		this.OldLabel.Location = new System.Drawing.Point(75, 278);
		this.OldLabel.Name = "OldLabel";
		this.OldLabel.Size = new System.Drawing.Size(26, 15);
		this.OldLabel.TabIndex = 20;
		this.OldLabel.Text = "Old";
		this.PaletteLabel.AutoSize = true;
		this.PaletteLabel.Location = new System.Drawing.Point(143, 278);
		this.PaletteLabel.Name = "PaletteLabel";
		this.PaletteLabel.Size = new System.Drawing.Size(90, 15);
		this.PaletteLabel.TabIndex = 21;
		this.PaletteLabel.Text = "Palette / Recent";
		this.UpdateTimer.Interval = 50;
		this.UpdateTimer.Tick += new System.EventHandler(this.UpdateTimer_Tick);
		base.AutoScaleDimensions = new System.Drawing.SizeF(7f, 15f);
		base.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		base.Controls.Add(this.PaletteLabel);
		base.Controls.Add(this.OldLabel);
		base.Controls.Add(this.NewLabel);
		base.Controls.Add(this.ARadio);
		base.Controls.Add(this.ATextBox);
		base.Controls.Add(this.HexLabel);
		base.Controls.Add(this.HexTextBox);
		base.Controls.Add(this.BTextBox);
		base.Controls.Add(this.BRadio);
		base.Controls.Add(this.GTextBox);
		base.Controls.Add(this.GRadio);
		base.Controls.Add(this.RTextBox);
		base.Controls.Add(this.RRadio);
		base.Controls.Add(this.VLabel);
		base.Controls.Add(this.VTextBox);
		base.Controls.Add(this.VRadio);
		base.Controls.Add(this.SLabel);
		base.Controls.Add(this.STextBox);
		base.Controls.Add(this.SRadio);
		base.Controls.Add(this.HLabel);
		base.Controls.Add(this.HTextBox);
		base.Controls.Add(this.HRadio);
		this.DoubleBuffered = true;
		base.Name = "ColourPicker";
		base.Size = new System.Drawing.Size(450, 360);
		base.MouseDown += new System.Windows.Forms.MouseEventHandler(this.ColourPicker_MouseDown);
		base.MouseMove += new System.Windows.Forms.MouseEventHandler(this.ColourPicker_MouseMove);
		base.MouseUp += new System.Windows.Forms.MouseEventHandler(this.ColourPicker_MouseUp);
		base.ResumeLayout(false);
		base.PerformLayout();
	}
}
