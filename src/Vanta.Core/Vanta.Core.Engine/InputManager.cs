using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Rendering.DirectX;
using Vanta.Core.Utilities;
using SharpDX.XInput;

namespace Vanta.Core.Engine;

public class InputManager
{
	public delegate void InputButtonEventHandler(string id, bool pressed);

	public VantaCore Core;

	public Controller Controller;

	public State ControllerState;

	public State ControllerStatePrev;

	public Vector4 MainAxes = Vector4.Zero;

	public Vector4 MainAxesPrev = Vector4.Zero;

	public Vector2 Triggers = Vector2.Zero;

	public Vector2 TriggersPrev = Vector2.Zero;

	public GamepadButtonFlags GamepadButtons;

	public bool XInputEnabled;

	public float LThumbX;

	public float LThumbY;

	public float RThumbX;

	public float RThumbY;

	public float LTrigger;

	public float RTrigger;

	public static Setting LThumbSensitivity = Settings.Register("Input.LThumbSensitivity", SettingType.Float, 2f);

	public static Setting RThumbSensitivity = Settings.Register("Input.RThumbSensitivity", SettingType.Float, 2f);

	public static Setting LThumbInvert = Settings.Register("Input.LThumbInvert", SettingType.Bool, false);

	public static Setting RThumbInvert = Settings.Register("Input.RThumbInvert", SettingType.Bool, false);

	public volatile bool AltPressed;

	public volatile bool CtrlPressed;

	public volatile bool ShiftPressed;

	public ulong[] KeyStatesRaw = new ulong[1024];

	public ulong[] KeyStatesCur = new ulong[1024];

	public bool KeyControlDisableThisFrame;

	public bool KeyControlDisabled;

	public object KeyStrokesSyncRoot = new object();

	public List<InputKeyStroke> KeyStrokesRaw = new List<InputKeyStroke>();

	public List<InputKeyStroke> KeyStrokes = new List<InputKeyStroke>();

	public InputKeys KeyModifiersRaw;

	public InputKeys KeyModifiers;

	public List<InputKeyShortcut> KeyShortcuts = new List<InputKeyShortcut>();

	public static Setting ZoomSpeed = Settings.Register("Input.ZoomSpeed", SettingType.Float, 0.01f);

	public static Setting MouseInvert = Settings.Register("Input.MouseInvert", SettingType.Bool, false);

	public static Setting MouseSensitivity = Settings.Register("Input.MouseSensitivity", SettingType.Float, 0.005f);

	public static Setting MouseWheelSensitivity = Settings.Register("Input.MouseWheelSensitivity", SettingType.Float, 0.1f);

	public bool MouseLButtonDown;

	public bool MouseRButtonDown;

	public bool MouseMButtonDown;

	public bool MouseMoved;

	public int MouseX;

	public int MouseY;

	public Vector2I MouseDownPoint;

	public Vector2I MouseLastPoint;

	public object MouseControlSyncRoot = new object();

	public int MouseControlX;

	public int MouseControlXDelta;

	public int MouseControlY;

	public int MouseControlYDelta;

	public int MouseControlWheel;

	public int MouseControlWheelDelta;

	public InputMouseButtons MouseControlButtons;

	public InputMouseButtons MouseControlButtonsPrev;

	public bool MouseControlLBPressed;

	public bool MouseControlRBPressed;

	public bool MouseControlMBPressed;

	public bool MouseControlLBJustPressed;

	public bool MouseControlRBJustPressed;

	public bool MouseControlMBJustPressed;

	public bool MouseControlLBJustReleased;

	public bool MouseControlRBJustReleased;

	public bool MouseControlMBJustReleased;

	public bool MouseCursorVisible = true;

	public bool MouseControlDisableThisFrame;

	public bool MouseControlDisabled;

	public int MouseControlDisabledXDelta;

	public int MouseControlDisabledYDelta;

	public int MouseControlDisabledWheelDelta;

	public float MouseControlXDeltaF;

	public float MouseControlYDeltaF;

	public float MouseControlXDeltaT;

	public float MouseControlYDeltaT;

	public float MouseControlWheelDeltaF;

	public bool MouseControlLeftDragOnly = true;

	public bool MouseWrapWhenDragging;

	public InputMouseCursor MouseCursorType;

	public InputMouseCursor MouseCursorTypeThisFrame;

	public bool MouseCursorTypeReset;

	public Vector2I MouseClickCountPos;

	public int MouseClickCountRaw;

	public int MouseClickCount;

	public float MouseClickCountTimer;

	public float MouseDoubleClickTime = 0.5f;

	public static Setting ButtonHoldTriggerTime = Settings.Register("Input.ButtonHoldTriggerTime", SettingType.Float, 1f);

	public static Setting ButtonTriggerThreshold = Settings.Register("Input.ButtonTriggerThreshold", SettingType.Float, 0.5f);

	public List<InputBinding> Bindings = new List<InputBinding>();

	public HashSet<string> CurrentStatesSet = new HashSet<string>();

	public HashSet<string> RemoveStatesSet = new HashSet<string>();

	public Dictionary<string, InputBindingState> InputStates = new Dictionary<string, InputBindingState>();

	public Dictionary<string, InputBindingState> OverrideStates = new Dictionary<string, InputBindingState>();

	public List<string> OverrideIDs = new List<string>();

	public List<InputBinding> Overrides = new List<InputBinding>();

	public ulong[] KeyOverrides = new ulong[1024];

	public InputMouseAxes MouseAxesOverrides;

	public InputMouseButtons MouseButtonOverrides;

	public GamepadButtonFlags GamepadButtonOverrides;

	public InputGamepadAxes GamepadAxesOverrides;

	public InputMouseAxes MouseAxesOverrideMask;

	public InputMouseButtons MouseButtonOverrideMask;

	public GamepadButtonFlags GamepadButtonOverrideMask;

	public InputGamepadAxes GamepadAxesOverrideMask;

	public Vector3 LookVector;

	public Vector3 MoveVector;

	public float ZoomValue;

	public bool HasMoved;

	public event InputButtonEventHandler OnButtonPressed;

	public event InputButtonEventHandler OnButtonReleased;

	public void Init(VantaCore core)
	{
		InputBindings.InitDefault();
		Core = core;
		Controller = new Controller(UserIndex.One);
		if (!Controller.IsConnected)
		{
			Controller[] array = new Controller[3]
			{
				new Controller(UserIndex.Two),
				new Controller(UserIndex.Three),
				new Controller(UserIndex.Four)
			};
			foreach (Controller controller in array)
			{
				if (controller.IsConnected)
				{
					Controller = controller;
					ControllerState = Controller.GetState();
					ControllerStatePrev = ControllerState;
					break;
				}
			}
		}
		else
		{
			ControllerState = Controller.GetState();
			ControllerStatePrev = ControllerState;
		}
	}

	public void Update(float elapsed)
	{
		XInputEnabled = Controller != null && Controller.IsConnected;
		if (XInputEnabled)
		{
			ControllerStatePrev = ControllerState;
			ControllerState = Controller.GetState();
			MainAxesPrev = MainAxes;
			TriggersPrev = Triggers;
			MainAxes = ControllerMainAxes();
			Triggers = ControllerTriggers();
			LThumbX = MainAxes.X * LThumbSensitivity.GetFloat();
			LThumbY = MainAxes.Y * LThumbSensitivity.GetFloat();
			RThumbX = MainAxes.Z * RThumbSensitivity.GetFloat();
			RThumbY = MainAxes.W * RThumbSensitivity.GetFloat();
			LThumbY = (LThumbInvert.GetBool() ? LThumbY : (0f - LThumbY));
			RThumbY = (RThumbInvert.GetBool() ? RThumbY : (0f - RThumbY));
			LTrigger = Triggers.X;
			RTrigger = Triggers.Y;
			GamepadButtons = ControllerState.Gamepad.Buttons;
		}
		else
		{
			LThumbX = 0f;
			LThumbY = 0f;
			RThumbX = 0f;
			RThumbY = 0f;
			LTrigger = 0f;
			RTrigger = 0f;
			GamepadButtons = GamepadButtonFlags.None;
		}
		bool flag = false;
		bool flag2 = false;
		bool flag3 = false;
		lock (MouseControlSyncRoot)
		{
			MouseMoved = MouseControlX != 0 || MouseControlY != 0;
			if (MouseControlDisableThisFrame)
			{
				MouseControlXDelta = 0;
				MouseControlYDelta = 0;
				MouseControlWheelDelta = 0;
				MouseControlDisabledXDelta = MouseControlX;
				MouseControlDisabledYDelta = MouseControlY;
				MouseControlDisabledWheelDelta = MouseControlWheel;
			}
			else
			{
				MouseControlXDelta = MouseControlX;
				MouseControlYDelta = MouseControlY;
				MouseControlWheelDelta = MouseControlWheel;
				MouseControlDisabledXDelta = 0;
				MouseControlDisabledYDelta = 0;
				MouseControlDisabledWheelDelta = 0;
			}
			MouseControlDisabled = MouseControlDisableThisFrame;
			MouseControlDisableThisFrame = false;
			InputMouseButtons num = ((!MouseControlDisabled) ? MouseControlButtons : InputMouseButtons.None);
			InputMouseButtons inputMouseButtons = ((!MouseControlDisabled) ? MouseControlButtonsPrev : InputMouseButtons.None);
			flag = (num & InputMouseButtons.Left) > InputMouseButtons.None;
			flag2 = (num & InputMouseButtons.Right) > InputMouseButtons.None;
			flag3 = (num & InputMouseButtons.Middle) > InputMouseButtons.None;
			MouseControlLBPressed = flag;
			MouseControlRBPressed = flag2;
			MouseControlMBPressed = flag3;
			MouseControlLBJustPressed = flag && (inputMouseButtons & InputMouseButtons.Left) == 0;
			MouseControlRBJustPressed = flag2 && (inputMouseButtons & InputMouseButtons.Right) == 0;
			MouseControlMBJustPressed = flag3 && (inputMouseButtons & InputMouseButtons.Middle) == 0;
			MouseControlLBJustReleased = !flag && (inputMouseButtons & InputMouseButtons.Left) != 0;
			MouseControlRBJustReleased = !flag2 && (inputMouseButtons & InputMouseButtons.Right) != 0;
			MouseControlMBJustReleased = !flag3 && (inputMouseButtons & InputMouseButtons.Middle) != 0;
			MouseControlX = 0;
			MouseControlY = 0;
			MouseControlWheel = 0;
			MouseControlButtonsPrev = MouseControlButtons;
			float num2 = MouseSensitivity.GetFloat();
			float num3 = MouseWheelSensitivity.GetFloat();
			MouseControlXDeltaF = (float)MouseControlXDelta * num2;
			MouseControlYDeltaF = (float)MouseControlYDelta * num2;
			MouseControlXDeltaT = MouseControlXDeltaF;
			MouseControlYDeltaT = MouseControlYDeltaF;
			MouseControlWheelDeltaF = (float)MouseControlWheelDelta * num3;
			if (MouseControlLeftDragOnly && !flag)
			{
				MouseControlXDeltaT = 0f;
				MouseControlYDeltaT = 0f;
			}
			MouseClickCountTimer += elapsed;
			if (MouseClickCountRaw > 0)
			{
				if (MouseClickCount == 0)
				{
					MouseClickCountPos = MouseDownPoint;
					MouseClickCountTimer = 0f;
				}
				if (MouseClickCountTimer <= MouseDoubleClickTime)
				{
					if (MouseClickCountPos == MouseDownPoint)
					{
						MouseClickCount += MouseClickCountRaw;
					}
					else
					{
						MouseClickCount = 0;
					}
				}
			}
			else if (MouseClickCountTimer >= MouseDoubleClickTime)
			{
				MouseClickCount = 0;
			}
			MouseClickCountRaw = 0;
		}
		if (MouseCursorTypeThisFrame == InputMouseCursor.Default)
		{
			if (MouseCursorTypeReset)
			{
				SetMouseCursorType(InputMouseCursor.Default);
				MouseCursorTypeReset = false;
			}
		}
		else
		{
			MouseCursorTypeThisFrame = InputMouseCursor.Default;
			MouseCursorTypeReset = true;
		}
		KeyControlDisabled = KeyControlDisableThisFrame;
		if (!KeyControlDisableThisFrame)
		{
			Buffer.BlockCopy(KeyStatesRaw, 0, KeyStatesCur, 0, 8192);
		}
		else
		{
			Array.Clear(KeyStatesCur);
			KeyControlDisableThisFrame = false;
			AltPressed = false;
			CtrlPressed = false;
			ShiftPressed = false;
		}
		lock (KeyStrokesSyncRoot)
		{
			KeyModifiers = KeyModifiersRaw;
			KeyStrokes.Clear();
			KeyStrokes.AddRange(KeyStrokesRaw);
			KeyStrokesRaw.Clear();
		}
		lock (InputBindings.SyncRoot)
		{
			Bindings.Clear();
			Dictionary<string, InputBinding> allBindings = InputBindings.AllBindings;
			foreach (KeyValuePair<string, InputBinding> item in allBindings)
			{
				Bindings.Add(item.Value);
			}
			Overrides.Clear();
			foreach (string overrideID in OverrideIDs)
			{
				if (allBindings.TryGetValue(overrideID, out var value))
				{
					Overrides.Add(value);
				}
			}
			OverrideIDs.Clear();
		}
		ClearOverrideFlags();
		for (int i = 0; i < Overrides.Count; i++)
		{
			InputBinding b = Overrides[i];
			OverrideStates.TryGetValue(b.ID, out var value2);
			InputBindingState currentBindingState = GetCurrentBindingState(in b, in value2, elapsed);
			OverrideStates[b.ID] = currentBindingState;
		}
		RemoveUnusedStates(OverrideStates, Overrides);
		for (int j = 0; j < Overrides.Count; j++)
		{
			SetOverrideFlags(Overrides[j]);
		}
		UpdateOverrideMasks();
		for (int k = 0; k < Bindings.Count; k++)
		{
			InputBinding b2 = Bindings[k];
			InputStates.TryGetValue(b2.ID, out var value3);
			InputBindingState currentBindingState2 = GetCurrentBindingState(in b2, in value3, elapsed);
			InputStates[b2.ID] = currentBindingState2;
			if (OnButtonPressed != null && currentBindingState2.ButtonJustPressed)
			{
				OnButtonPressed(b2.ID, pressed: true);
			}
			if (OnButtonReleased != null && currentBindingState2.ButtonJustReleased)
			{
				OnButtonReleased(b2.ID, pressed: false);
			}
		}
		RemoveUnusedStates(InputStates, Bindings);
		Vector3 zero = Vector3.Zero;
		Vector3 zero2 = Vector3.Zero;
		float num4 = 0f;
		if (InputStates.TryGetValue("LookUp", out var value4))
		{
			zero.Y -= value4.AnalogValue;
		}
		if (InputStates.TryGetValue("LookDown", out value4))
		{
			zero.Y += value4.AnalogValue;
		}
		if (InputStates.TryGetValue("LookLeft", out value4))
		{
			zero.X -= value4.AnalogValue;
		}
		if (InputStates.TryGetValue("LookRight", out value4))
		{
			zero.X += value4.AnalogValue;
		}
		if (InputStates.TryGetValue("RollLeft", out value4))
		{
			zero.Z -= value4.AnalogValue;
		}
		if (InputStates.TryGetValue("RollRight", out value4))
		{
			zero.Z += value4.AnalogValue;
		}
		if (InputStates.TryGetValue("MoveUp", out value4))
		{
			zero2.Z += value4.AnalogValue;
		}
		if (InputStates.TryGetValue("MoveDown", out value4))
		{
			zero2.Z -= value4.AnalogValue;
		}
		if (InputStates.TryGetValue("MoveLeft", out value4))
		{
			zero2.X -= value4.AnalogValue;
		}
		if (InputStates.TryGetValue("MoveRight", out value4))
		{
			zero2.X += value4.AnalogValue;
		}
		if (InputStates.TryGetValue("MoveForward", out value4))
		{
			zero2.Y += value4.AnalogValue;
		}
		if (InputStates.TryGetValue("MoveBackward", out value4))
		{
			zero2.Y -= value4.AnalogValue;
		}
		if (InputStates.TryGetValue("ZoomIn", out value4))
		{
			num4 -= value4.AnalogValue;
		}
		if (InputStates.TryGetValue("ZoomOut", out value4))
		{
			num4 += value4.AnalogValue;
		}
		MoveVector = zero2;
		LookVector = zero;
		ZoomValue = num4 * ZoomSpeed.GetFloat();
		HasMoved = MouseMoved || MoveVector != Vector3.Zero || LookVector != Vector3.Zero || ZoomValue != 0f;
	}

	private InputBindingState GetCurrentBindingState(in InputBinding b, in InputBindingState prev, float elapsed)
	{
		InputBindingState result = default;
		float num = (b.TimeIntegrate ? elapsed : 1f);
		InputKeys[] keys = b.Keys;
		if (keys != null)
		{
			foreach (InputKeys inputKeys in keys)
			{
				switch (inputKeys)
				{
				case InputKeys.Control:
					if (!CtrlPressed)
					{
						continue;
					}
					result.KeyValue = num;
					break;
				case InputKeys.Alt:
					if (!AltPressed)
					{
						continue;
					}
					result.KeyValue = num;
					break;
				case InputKeys.Shift:
					if (!ShiftPressed)
					{
						continue;
					}
					result.KeyValue = num;
					break;
				default:
				{
					GetKeyStateBit(inputKeys, out var idx, out var bit);
					bool flag = BitUtil.IsBitSet(KeyStatesCur[idx], bit);
					bool flag2 = BitUtil.IsBitSet(KeyOverrides[idx], bit);
					if (!flag || flag2)
					{
						continue;
					}
					result.KeyValue = num;
					break;
				}
				}
				break;
			}
		}
		if ((b.MouseButtons & MouseControlButtons & MouseButtonOverrideMask) != 0 && (!MouseControlDisabled || b.BypassMouseDisable))
		{
			result.MouseButtonValue = num;
		}
		if ((b.GamepadButtons & GamepadButtons & GamepadButtonOverrideMask) != 0)
		{
			result.GamepadButtonValue = num;
		}
		InputMouseAxes inputMouseAxes = b.MouseAxes & MouseAxesOverrideMask;
		if (inputMouseAxes != InputMouseAxes.None)
		{
			if ((inputMouseAxes & InputMouseAxes.PositiveX) != 0)
			{
				result.MouseAxesValue += Math.Max(0f, MouseControlXDeltaT);
			}
			if ((inputMouseAxes & InputMouseAxes.NegativeX) != 0)
			{
				result.MouseAxesValue += Math.Max(0f, 0f - MouseControlXDeltaT);
			}
			if ((inputMouseAxes & InputMouseAxes.PositiveY) != 0)
			{
				result.MouseAxesValue += Math.Max(0f, MouseControlYDeltaT);
			}
			if ((inputMouseAxes & InputMouseAxes.NegativeY) != 0)
			{
				result.MouseAxesValue += Math.Max(0f, 0f - MouseControlYDeltaT);
			}
			if ((inputMouseAxes & InputMouseAxes.WheelDown) != 0)
			{
				result.MouseAxesValue += Math.Max(0f, 0f - MouseControlWheelDeltaF);
			}
			if ((inputMouseAxes & InputMouseAxes.WheelUp) != 0)
			{
				result.MouseAxesValue += Math.Max(0f, MouseControlWheelDeltaF);
			}
		}
		InputGamepadAxes inputGamepadAxes = b.GamepadAxes & GamepadAxesOverrideMask;
		if (inputGamepadAxes != InputGamepadAxes.None)
		{
			if ((inputGamepadAxes & InputGamepadAxes.LThumbPositiveX) != 0)
			{
				result.GamepadAxesValue += Math.Max(0f, LThumbX * num);
			}
			if ((inputGamepadAxes & InputGamepadAxes.LThumbNegativeX) != 0)
			{
				result.GamepadAxesValue += Math.Max(0f, (0f - LThumbX) * num);
			}
			if ((inputGamepadAxes & InputGamepadAxes.LThumbPositiveY) != 0)
			{
				result.GamepadAxesValue += Math.Max(0f, LThumbY * num);
			}
			if ((inputGamepadAxes & InputGamepadAxes.LThumbNegativeY) != 0)
			{
				result.GamepadAxesValue += Math.Max(0f, (0f - LThumbY) * num);
			}
			if ((inputGamepadAxes & InputGamepadAxes.RThumbPositiveX) != 0)
			{
				result.GamepadAxesValue += Math.Max(0f, RThumbX * num);
			}
			if ((inputGamepadAxes & InputGamepadAxes.RThumbNegativeX) != 0)
			{
				result.GamepadAxesValue += Math.Max(0f, (0f - RThumbX) * num);
			}
			if ((inputGamepadAxes & InputGamepadAxes.RThumbPositiveY) != 0)
			{
				result.GamepadAxesValue += Math.Max(0f, RThumbY * num);
			}
			if ((inputGamepadAxes & InputGamepadAxes.RThumbNegativeY) != 0)
			{
				result.GamepadAxesValue += Math.Max(0f, (0f - RThumbY) * num);
			}
			if ((inputGamepadAxes & InputGamepadAxes.LTrigger) != 0)
			{
				result.GamepadAxesValue += Math.Max(0f, LTrigger * num);
			}
			if ((inputGamepadAxes & InputGamepadAxes.RTrigger) != 0)
			{
				result.GamepadAxesValue += Math.Max(0f, RTrigger * num);
			}
		}
		result.AnalogValue = result.KeyValue + result.MouseButtonValue + result.GamepadButtonValue + result.MouseAxesValue + result.GamepadAxesValue;
		result.ButtonPressed = result.AnalogValue > ButtonTriggerThreshold.GetFloat();
		float num2 = ButtonHoldTriggerTime.GetFloat();
		result.ButtonJustPressed = !prev.ButtonPressed && result.ButtonPressed;
		result.ButtonJustReleased = prev.ButtonPressed && !result.ButtonPressed;
		result.ButtonHoldTime = (result.ButtonPressed ? (prev.ButtonHoldTime + elapsed) : 0f);
		result.ButtonHoldProgress = FloatUtil.Saturate(result.ButtonHoldTime / num2);
		result.ButtonHoldTrigger = !prev.ButtonHoldTrigger && result.ButtonHoldTime >= num2;
		return result;
	}

	private void SetOverrideFlags(in InputBinding b)
	{
		InputKeys[] keys = b.Keys;
		if (keys != null)
		{
			foreach (InputKeys k in keys)
			{
				GetKeyStateBit(k, out var idx, out var bit);
				KeyOverrides[idx] = BitUtil.SetBit(KeyOverrides[idx], bit);
			}
		}
		MouseAxesOverrides |= b.MouseAxes;
		MouseButtonOverrides |= b.MouseButtons;
		GamepadButtonOverrides |= b.GamepadButtons;
		GamepadAxesOverrides |= b.GamepadAxes;
	}

	private void ClearOverrideFlags()
	{
		Array.Clear(KeyOverrides);
		MouseAxesOverrides = InputMouseAxes.None;
		MouseButtonOverrides = InputMouseButtons.None;
		GamepadButtonOverrides = GamepadButtonFlags.None;
		GamepadAxesOverrides = InputGamepadAxes.None;
		UpdateOverrideMasks();
	}

	private void UpdateOverrideMasks()
	{
		MouseAxesOverrideMask = ~MouseAxesOverrides;
		MouseButtonOverrideMask = ~MouseButtonOverrides;
		GamepadButtonOverrideMask = (GamepadButtonFlags)(~(uint)GamepadButtonOverrides);
		GamepadAxesOverrideMask = ~GamepadAxesOverrides;
	}

	private void RemoveUnusedStates(Dictionary<string, InputBindingState> states, List<InputBinding> currentBindings)
	{
		CurrentStatesSet.Clear();
		for (int i = 0; i < currentBindings.Count; i++)
		{
			CurrentStatesSet.Add(currentBindings[i].ID);
		}
		RemoveStatesSet.Clear();
		foreach (KeyValuePair<string, InputBindingState> state in states)
		{
			if (!CurrentStatesSet.Contains(state.Key))
			{
				RemoveStatesSet.Add(state.Key);
			}
		}
		foreach (string item in RemoveStatesSet)
		{
			states.Remove(item);
		}
		CurrentStatesSet.Clear();
		RemoveStatesSet.Clear();
	}

	public InputBindingState GetState(string id)
	{
		InputStates.TryGetValue(id, out var value);
		return value;
	}

	public float GetAnalogState(string id)
	{
		InputStates.TryGetValue(id, out var value);
		return value.AnalogValue;
	}

	public bool IsButtonPressed(string id)
	{
		InputStates.TryGetValue(id, out var value);
		return value.ButtonPressed;
	}

	public bool IsButtonJustPressed(string id)
	{
		InputStates.TryGetValue(id, out var value);
		return value.ButtonJustPressed;
	}

	public bool IsButtonJustReleased(string id)
	{
		InputStates.TryGetValue(id, out var value);
		return value.ButtonJustReleased;
	}

	public bool IsButtonHoldTriggered(string id, out float progress)
	{
		InputStates.TryGetValue(id, out var value);
		progress = value.ButtonHoldProgress;
		return value.ButtonHoldTrigger;
	}

	public bool IsOverrideButtonJustPressed(string id)
	{
		OverrideIDs.Add(id);
		OverrideStates.TryGetValue(id, out var value);
		return value.ButtonJustPressed;
	}

	public InputBindingState GetOverrideState(string id)
	{
		OverrideIDs.Add(id);
		OverrideStates.TryGetValue(id, out var value);
		return value;
	}

	public bool KeyBindingMatch(InputKeys k, string id)
	{
		InputBinding value = null;
		lock (InputBindings.SyncRoot)
		{
			InputBindings.AllBindings.TryGetValue(id, out value);
		}
		InputKeys[] array = value?.Keys;
		if (array != null)
		{
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i] == k)
				{
					return true;
				}
			}
		}
		return false;
	}

	private Vector4 ControllerMainAxes()
	{
		Gamepad gamepad = ControllerState.Gamepad;
		short num = 7849;
		short num2 = 8689;
		float num3 = -(-32768 + num);
		float num4 = 32767 - num;
		float num5 = -(-32768 + num2);
		float num6 = 32767 - num2;
		float x;
		if (gamepad.LeftThumbX < 0)
		{
			x = Math.Min((float)(gamepad.LeftThumbX + num) / num3, 0f);
		}
		else
		{
			x = ((gamepad.LeftThumbX > 0) ? Math.Max((float)(gamepad.LeftThumbX - num) / num4, 0f) : 0f);
		}
		float y;
		if (gamepad.LeftThumbY < 0)
		{
			y = Math.Min((float)(gamepad.LeftThumbY + num) / num3, 0f);
		}
		else
		{
			y = ((gamepad.LeftThumbY > 0) ? Math.Max((float)(gamepad.LeftThumbY - num) / num4, 0f) : 0f);
		}
		float z;
		if (gamepad.RightThumbX < 0)
		{
			z = Math.Min((float)(gamepad.RightThumbX + num2) / num5, 0f);
		}
		else
		{
			z = ((gamepad.RightThumbX > 0) ? Math.Max((float)(gamepad.RightThumbX - num2) / num6, 0f) : 0f);
		}
		float w;
		if (gamepad.RightThumbY < 0)
		{
			w = Math.Min((float)(gamepad.RightThumbY + num2) / num5, 0f);
		}
		else
		{
			w = ((gamepad.RightThumbY > 0) ? Math.Max((float)(gamepad.RightThumbY - num2) / num6, 0f) : 0f);
		}
		return new Vector4(x, y, z, w);
	}

	private Vector2 ControllerTriggers()
	{
		Gamepad gamepad = ControllerState.Gamepad;
		byte b = 30;
		float num = 255 - b;
		float x = Math.Max((float)(gamepad.LeftTrigger - b) / num, 0f);
		float y = Math.Max((float)(gamepad.RightTrigger - b) / num, 0f);
		return new Vector2(x, y);
	}

	public bool IsControllerButtonPressed(GamepadButtonFlags b)
	{
		return (ControllerState.Gamepad.Buttons & b) != 0;
	}

	public bool IsControllerButtonJustPressed(GamepadButtonFlags b)
	{
		if ((ControllerState.Gamepad.Buttons & b) != 0)
		{
			return (ControllerStatePrev.Gamepad.Buttons & b) == 0;
		}
		return false;
	}

	private void GetKeyStateBit(InputKeys k, out int idx, out int bit)
	{
		idx = ((int)k >> 6) & 0x3FF;
		bit = (int)(k & (InputKeys.IMEModeChange | InputKeys.Space));
	}

	private void SetKeyState(InputKeys k, InputKeys modifiers, bool pressed)
	{
		AltPressed = (modifiers & InputKeys.Alt) > InputKeys.None;
		CtrlPressed = (modifiers & InputKeys.Control) > InputKeys.None;
		ShiftPressed = (modifiers & InputKeys.Shift) > InputKeys.None;
		GetKeyStateBit(k, out var idx, out var bit);
		KeyStatesRaw[idx] = BitUtil.UpdateBit(KeyStatesRaw[idx], bit, pressed);
		lock (KeyStrokesSyncRoot)
		{
			KeyModifiersRaw = modifiers;
			KeyStrokesRaw.Add(new InputKeyStroke(k, modifiers, pressed));
		}
	}

	public void RegisterKeyShortcut(string id, Action action, InputKeys key, InputKeys modifiers, bool alwaysActive = false)
	{
		for (int i = 0; i < KeyShortcuts.Count; i++)
		{
			InputKeyShortcut inputKeyShortcut = KeyShortcuts[i];
			if (inputKeyShortcut.ID == id)
			{
				inputKeyShortcut.Action = action;
				return;
			}
		}
		KeyShortcuts.Add(new InputKeyShortcut(id, action, key, modifiers, alwaysActive));
	}

	public void KeyPress(char c)
	{
		lock (KeyStrokesSyncRoot)
		{
			KeyStrokesRaw.Add(new InputKeyStroke(c, KeyModifiersRaw));
		}
	}

	public void KeyDown(InputKeys k, InputKeys modifiers)
	{
		if (k != InputKeys.None)
		{
			for (int i = 0; i < KeyShortcuts.Count; i++)
			{
				InputKeyShortcut inputKeyShortcut = KeyShortcuts[i];
				if (inputKeyShortcut.Key == k && inputKeyShortcut.Modifiers == modifiers && (!KeyControlDisabled || inputKeyShortcut.AlwaysActive))
				{
					inputKeyShortcut.Action?.Invoke();
					return;
				}
			}
		}
		SetKeyState(k, modifiers, pressed: true);
	}

	public void KeyUp(InputKeys k, InputKeys modifiers)
	{
		SetKeyState(k, modifiers, pressed: false);
	}

	public void KeyboardStop()
	{
		AltPressed = false;
		CtrlPressed = false;
		ShiftPressed = false;
		Array.Clear(KeyStatesRaw);
		Array.Clear(KeyStatesCur);
		MoveVector = Vector3.Zero;
		LookVector = Vector3.Zero;
	}

	public void MouseReset(int x, int y)
	{
		lock (MouseControlSyncRoot)
		{
			MouseX = x;
			MouseY = y;
		}
	}

	public void MouseDown(int x, int y, InputMouseButtons b, InputKeys modifiers)
	{
		AltPressed = (modifiers & InputKeys.Alt) > InputKeys.None;
		CtrlPressed = (modifiers & InputKeys.Control) > InputKeys.None;
		ShiftPressed = (modifiers & InputKeys.Shift) > InputKeys.None;
		lock (MouseControlSyncRoot)
		{
			switch (b)
			{
			case InputMouseButtons.Left:
				MouseLButtonDown = true;
				break;
			case InputMouseButtons.Right:
				MouseRButtonDown = true;
				break;
			case InputMouseButtons.Middle:
				MouseMButtonDown = true;
				break;
			}
			MouseDownPoint = new Vector2I(x, y);
			if (MouseCursorVisible)
			{
				MouseX = x;
				MouseY = y;
				MouseLastPoint = MouseDownPoint;
			}
			MouseControlButtons |= b;
			MouseClickCountRaw++;
		}
	}

	public void MouseUp(int x, int y, InputMouseButtons b, InputKeys modifiers)
	{
		AltPressed = (modifiers & InputKeys.Alt) > InputKeys.None;
		CtrlPressed = (modifiers & InputKeys.Control) > InputKeys.None;
		ShiftPressed = (modifiers & InputKeys.Shift) > InputKeys.None;
		lock (MouseControlSyncRoot)
		{
			switch (b)
			{
			case InputMouseButtons.Left:
				MouseLButtonDown = false;
				break;
			case InputMouseButtons.Right:
				MouseRButtonDown = false;
				break;
			case InputMouseButtons.Middle:
				MouseMButtonDown = false;
				break;
			}
			if (MouseCursorVisible)
			{
				MouseX = x;
				MouseY = y;
				MouseLastPoint = new Vector2I(x, y);
			}
			MouseControlButtons &= ~b;
		}
	}

	public void MouseMove(int x, int y, InputMouseButtons b, InputKeys modifiers)
	{
		AltPressed = (modifiers & InputKeys.Alt) > InputKeys.None;
		CtrlPressed = (modifiers & InputKeys.Control) > InputKeys.None;
		ShiftPressed = (modifiers & InputKeys.Shift) > InputKeys.None;
		lock (MouseControlSyncRoot)
		{
			int num = x - MouseX;
			int num2 = y - MouseY;
			if (MouseInvert.GetBool())
			{
				num2 = -num2;
			}
			if (MouseCursorVisible)
			{
				MouseX = x;
				MouseY = y;
				MouseLastPoint = new Vector2I(x, y);
			}
			MouseControlX += num;
			MouseControlY += num2;
		}
	}

	public void MouseWheel(int d)
	{
		if (d != 0)
		{
			lock (MouseControlSyncRoot)
			{
				MouseControlWheel += d;
			}
		}
	}

	public void SetMouseCursorVisible(bool visible)
	{
		if (visible != MouseCursorVisible)
		{
			Core.Form?.SetCursorHidden(!visible);
		}
	}

	public void SetMouseCursorVisibleCallback(bool visible, int x, int y)
	{
		lock (MouseControlSyncRoot)
		{
			MouseCursorVisible = visible;
			MouseControlLeftDragOnly = visible;
			MouseX = x;
			MouseY = y;
			MouseLastPoint = new Vector2I(x, y);
		}
	}

	public void SetMouseCursorType(InputMouseCursor type)
	{
		if (type != MouseCursorType)
		{
			DXForm form = Core.Form;
			if (form != null)
			{
				form.SetCursorType(type);
				MouseCursorType = type;
			}
		}
	}

	public void SetMouseCursorTypeThisFrame(InputMouseCursor type)
	{
		SetMouseCursorType(type);
		MouseCursorTypeThisFrame = type;
	}
}
