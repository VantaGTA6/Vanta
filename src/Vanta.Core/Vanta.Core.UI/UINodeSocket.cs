using System;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.UI;

public class UINodeSocket : UIControl
{
	public UINodeSocketDirection Direction;

	public BaseFieldType Type;

	public NodeAppParamDef ParamDef;

	public UINodeConnection InputConnection;

	public UINodeConnection[] OutputConnections;

	public UIControl SocketHandle;

	public UIText NameText;

	public UITextEdit ConstText;

	public UICheckbox ConstCheck;

	public float Zoom = 1f;

	public float NameWidth;

	public float ConstWidth;

	public float SocketWidth;

	public UINode Node => Parent as UINode;

	public string Name => NameText?.Text ?? "";

	public float ConnectedWidth => SocketWidth + NameWidth;

	public float UnconnectedWidth => ConnectedWidth + ConstWidth;

	public float ZoomedWidth => (IsConnected ? ConnectedWidth : UnconnectedWidth) * Zoom;

	public float ZoomedHeight => 20f * Zoom;

	public bool IsInput => Direction == UINodeSocketDirection.Input;

	public bool IsOutput => Direction == UINodeSocketDirection.Output;

	public bool IsConnected
	{
		get
		{
			if (!IsInput)
			{
				UINodeConnection[] outputConnections = OutputConnections;
				if (outputConnections == null)
				{
					return false;
				}
				return outputConnections.Length != 0;
			}
			return InputConnection != null;
		}
	}

	public Vector2 ConnectionPoint => (Node?.Position.XY() ?? default(Vector2)) + Position.XY() + SocketHandle.Position.XY() + new Vector2(7f * Zoom);

	public string ConstString
	{
		get
		{
			string text = ConstText?.Text;
			if (text == null)
			{
				UICheckbox constCheck = ConstCheck;
				if (constCheck == null)
				{
					return null;
				}
				text = constCheck.Checked.ToString();
			}
			return text;
		}
	}

	public UINodeSocket(UINodeSocketDirection dir, BaseFieldType type, string name = null)
	{
		Direction = dir;
		Type = type;
		bool isInput = IsInput;
		SocketWidth = 20f;
		ConstWidth = 0f;
		if (isInput)
		{
			ConstWidth = ((type == BaseFieldType.Boolean) ? 25 : 40);
		}
		if (!string.IsNullOrEmpty(name))
		{
			NameText = new UIText(name, autosize: true);
			NameText.SetDesignPosition(isInput ? SocketWidth : 0f, 1f);
			NameWidth = NameText.Size.X + 1f;
			if (isInput)
			{
				NameWidth = FloatUtil.QuantizeRound(NameWidth, 5f);
			}
		}
		float x = (isInput ? 0f : (NameWidth + 6f));
		SocketHandle = new UIControl();
		SocketHandle.SetDesignSize(14f, 14f);
		SocketHandle.SetDesignPosition(x, 4f);
		SocketHandle.CanFocus = true;
		SocketHandle.CaptureKeyStrokes = true;
		SocketHandle.DrawBacking = true;
		SocketHandle.BackColour = new ColourF(0.5f, 0.5f, 0.5f, 1f);
		SocketHandle.TextureMode = UITextureMode.DistanceField;
		SocketHandle.Texture = UIIcons.NodeSocket.Unconnected;
		SocketHandle.OnKeyStroke += SocketHandle_OnKeyStroke;
		SocketHandle.OnMouseDown += SocketHandle_OnMouseDown;
		SocketHandle.OnMouseUp += SocketHandle_OnMouseUp;
		if (isInput)
		{
			float x2 = SocketWidth + NameWidth + 3f;
			if (type == BaseFieldType.Boolean)
			{
				ConstCheck = new UICheckbox("");
				ConstCheck.SetDesignPosition(x2, 0f);
				ConstCheck.OnClick += ConstCheck_OnClick;
				ConstCheck.OnMouseDown += ConstCheck_OnMouseDown;
			}
			else
			{
				ConstText = new UITextEdit();
				ConstText.HoverAnimColour.OffColour = new ColourF(1f, 1f, 1f, 0f);
				ConstText.HoverAnimColour.OnColour = new ColourF(1f, 1f, 1f, 0.1f);
				ConstText.FocusAnimColour.OnColour = new ColourF(0f, 0f, 0f, 0.2f);
				ConstText.SetDesignPosition(x2, 0f);
				ConstText.SetDesignSize(ConstWidth - 3f, 20f);
				ConstText.OnTextChanged += ConstText_OnTextChanged;
				ConstText.OnMouseDown += ConstText_OnMouseDown;
			}
		}
		SetDesignSize(UnconnectedWidth, 20f);
		if (SocketHandle != null)
		{
			Add(SocketHandle);
		}
		if (NameText != null)
		{
			Add(NameText);
		}
		if (ConstText != null)
		{
			Add(ConstText);
		}
		if (ConstCheck != null)
		{
			Add(ConstCheck);
		}
		ArrangeUI(zoomChange: false);
	}

	public UINodeSocket(UINodeSocketDirection dir, in NodeAppParamDef def)
		: this(dir, def.Type, def.Name)
	{
		ParamDef = def;
	}

	public void SetZoom(float zoom)
	{
		Zoom = zoom;
		NameText?.SetFont((Zoom <= 0.5f) ? UIFont.TinyFont : UIFont.SmallFont);
		ArrangeUI(zoomChange: true);
	}

	public void ArrangeUI(bool zoomChange)
	{
		bool isConnected = IsConnected;
		if (ConstText != null)
		{
			if (isConnected && ConstText.Parent == this)
			{
				Remove(ConstText);
			}
			if (!isConnected && ConstText.Parent == null)
			{
				Add(ConstText);
			}
		}
		if (ConstCheck != null)
		{
			if (isConnected && ConstCheck.Parent == this)
			{
				Remove(ConstCheck);
			}
			if (!isConnected && ConstCheck.Parent == null)
			{
				Add(ConstCheck);
			}
		}
		if (zoomChange)
		{
			bool isInput = IsInput;
			SetDesignSize(ZoomedWidth, ZoomedHeight);
			float x = (isInput ? 0f : MathF.Round((NameWidth + 6f) * Zoom, MidpointRounding.ToZero));
			float y = 4f * Zoom;
			float num = 14f * Zoom;
			float x2 = (isInput ? (SocketWidth * Zoom) : 0f);
			float num2 = ((Zoom > 1f) ? MathF.Round(Zoom * 5f) : ((float)((Zoom == 1f) ? 1 : ((Zoom == 0.75f) ? (-1) : 0))));
			bool visible = Zoom >= 0.5f;
			float x3 = SocketWidth * Zoom + NameWidth + (float)((Zoom >= 1f) ? 3 : 0);
			float x4 = ConstWidth * Zoom - 3f;
			float y2 = num2 - 1f;
			bool flag = Zoom >= 1f;
			SocketHandle.SetDesignSize(num, num);
			SocketHandle.SetDesignPosition(x, y);
			if (NameText != null)
			{
				NameText.SetDesignPosition(x2, num2);
				NameText.Visible = visible;
			}
			if (flag)
			{
				ConstText?.SetDesignPosition(x3, y2);
				ConstText?.SetDesignSize(x4, 20f);
				ConstCheck?.SetDesignPosition(x3, y2);
			}
			if (ConstText != null)
			{
				ConstText.Visible = flag;
			}
			if (ConstCheck != null)
			{
				ConstCheck.Visible = flag;
			}
		}
	}

	public void ExpandUIForConstText()
	{
		if (ConstText != null)
		{
			ConstText.ResizeToFitText(40f * Zoom, 120f * Zoom);
			float num = FloatUtil.QuantizeUp((ConstText.Size.X + 3f) / Zoom, 10f);
			if (num != ConstWidth)
			{
				ConstWidth = num;
				SetDesignSize(ZoomedWidth, ZoomedHeight);
				Node?.ArrangeUI();
			}
		}
	}

	private void ConstText_OnTextChanged(UIControl control)
	{
		ExpandUIForConstText();
		Node?.Graph?.SocketConstChanged(this);
	}

	private void ConstText_OnMouseDown(UIControl control, int button, int clicks)
	{
		UINode node = Node;
		if (node != null)
		{
			if (button == 0 && !node.IsSelected)
			{
				node.MouseDown(button, clicks);
				node.MouseUp(button, clicks);
			}
			if (button == 1)
			{
				node.Graph?.CancelDragging();
			}
		}
	}

	private void ConstCheck_OnClick(UIControl control, int button)
	{
		Node?.Graph?.SocketConstChanged(this);
	}

	private void ConstCheck_OnMouseDown(UIControl control, int button, int clicks)
	{
		UINode node = Node;
		if (node != null && button == 0 && !node.IsSelected)
		{
			node.MouseDown(button, clicks);
			node.MouseUp(button, clicks);
		}
	}

	private void SocketHandle_OnKeyStroke(UIControl control, in InputKeyStroke key)
	{
		Node?.Graph?.KeyStroke(in key);
	}

	private void SocketHandle_OnMouseDown(UIControl control, int button, int clicks)
	{
		Node?.Graph?.SocketMouseDown(this, button, clicks);
	}

	private void SocketHandle_OnMouseUp(UIControl control, int button, int clicks)
	{
		Node?.Graph?.SocketMouseUp(this, button, clicks);
	}

	public void SetInputConnection(UINodeConnection conn, string constText)
	{
		if (!IsInput)
		{
			return;
		}
		InputConnection = conn;
		if (constText != null)
		{
			if (ConstText != null)
			{
				ConstText.SetText(constText, setsel: true, canundo: false, raiseevent: false);
				ExpandUIForConstText();
			}
			if (ConstCheck != null)
			{
				bool.TryParse(constText, out var result);
				ConstCheck.Checked = result;
			}
		}
		ArrangeUI(zoomChange: true);
		UpdateTexture();
		Node?.TryUpdateNumericType();
	}

	public void AddOutputConnection(UINodeConnection conn)
	{
		if (IsInput || conn == null)
		{
			return;
		}
		if (OutputConnections != null)
		{
			UINodeConnection[] outputConnections = OutputConnections;
			foreach (UINodeConnection uINodeConnection in outputConnections)
			{
				if (uINodeConnection == conn || uINodeConnection?.Destination == conn.Destination)
				{
					return;
				}
			}
		}
		ArrayUtil.Append(ref OutputConnections, in conn);
		UpdateTexture();
		Node?.TryUpdateNumericType();
	}

	public void RemoveOutputConnection(UINodeConnection conn)
	{
		if (!IsInput)
		{
			ArrayUtil.Delete(ref OutputConnections, in conn);
			UpdateTexture();
			Node?.TryUpdateNumericType();
		}
	}

	public void UpdateConnectionLines()
	{
		InputConnection?.UpdateConnectionLine();
		if (OutputConnections != null)
		{
			UINodeConnection[] outputConnections = OutputConnections;
			for (int i = 0; i < outputConnections.Length; i++)
			{
				outputConnections[i]?.UpdateConnectionLine();
			}
		}
	}

	public void UpdateColours()
	{
		UINodeGraph uINodeGraph = Node?.Graph;
		if (uINodeGraph == null || !uINodeGraph.ParamTypesDict.TryGetValue(Type, out var value))
		{
			return;
		}
		SocketHandle.BackColour = value.Colour;
		InputConnection?.UpdateColours();
		if (OutputConnections != null)
		{
			UINodeConnection[] outputConnections = OutputConnections;
			for (int i = 0; i < outputConnections.Length; i++)
			{
				outputConnections[i]?.UpdateColours();
			}
		}
	}

	public void UpdateTexture()
	{
		UpdateTexture(IsConnected);
	}

	public void UpdateTexture(bool connected)
	{
		SocketHandle.Texture = (connected ? UIIcons.NodeSocket.Connected : UIIcons.NodeSocket.Unconnected);
	}

	public bool IsConnectedTo(UINodeSocket socket)
	{
		if (socket == null)
		{
			return false;
		}
		if (InputConnection != null && InputConnection.Source == socket)
		{
			return true;
		}
		if (OutputConnections != null)
		{
			UINodeConnection[] outputConnections = OutputConnections;
			for (int i = 0; i < outputConnections.Length; i++)
			{
				if (outputConnections[i].Destination == socket)
				{
					return true;
				}
			}
		}
		return false;
	}

	public bool CanSetParamType(BaseFieldType type)
	{
		if (Type != BaseFieldType.None)
		{
			return false;
		}
		return Node?.CanSetParamType(type) ?? false;
	}
}
