using Accessibility;
using UnityEngine;

public class AccessibleUnityInput : IInput
{
	private Vector3 m_mousePosition;
	private bool[] m_buttonIsDown = new bool[3];
	private bool[] m_buttonWasDown = new bool[3];

	private static AccessibleUnityInput s_instance;

	private static bool m_enabled = true;

	private AccessibleUnityInput() { }

	public static AccessibleUnityInput Get()
    {
		if (s_instance == null)
        {
			s_instance = new AccessibleUnityInput();
        }

		return s_instance;
    }

	public bool GetMousePosition(out Vector3 position)
	{
		position = m_mousePosition;
		return m_enabled;
	}

	public Vector3 GetMousePosition()
	{
		return m_mousePosition;
	}

	public bool GetAnyKey(out bool value)
	{
		value = Input.anyKey;
		return m_enabled;
	}

	public bool GetAnyKeyDown(out bool value)
	{
		value = Input.anyKeyDown;
		return m_enabled;
	}

	public bool GetKey(KeyCode keycode, out bool value)
	{
		value = Input.GetKey(keycode);
		return m_enabled;
	}

	public bool GetKeyDown(KeyCode keycode, out bool value)
	{
		value = Input.GetKeyDown(keycode);
		return m_enabled;
	}

	public bool GetKeyUp(KeyCode keycode, out bool value)
	{
		value = Input.GetKeyUp(keycode);
		return m_enabled;
	}

	public bool GetMouseButton(int button, out bool value)
	{
		if (!IsValidButton(button))
        {
			AccLog.PrintWarning($"Attempted to GetMouseButton on invalid button {button}");
			value = false;
			return value;
        }

		value = m_buttonIsDown[button];
		return m_enabled;
	}

	public bool GetMouseButtonDown(int button, out bool value)
	{
		if (!IsValidButton(button))
        {
			AccLog.PrintWarning($"Attempted to GetMouseButtonDown on invalid button {button}");
			value = false;
			return value;
        }

		value = !m_buttonWasDown[button] && m_buttonIsDown[button];
		return m_enabled;
	}

	public bool GetMouseButtonUp(int button, out bool value)
	{
        if (!IsValidButton(button))
        {
			AccLog.PrintWarning($"Attempted to GetMouseButtonUp on invalid button {button}");
			value = false;
			return value;
        }

		value = m_buttonWasDown[button] && !m_buttonIsDown[button];
		return m_enabled;
	}

	internal void SetMousePosition(Vector3 pos)
    {
		m_mousePosition = pos;
    }

	// Must only be called once per frame per button!
	internal void SetMouseButtonDown(int button, bool isDown)
    {
		if (!IsValidButton(button))
        {
			AccLog.PrintWarning($"Attempted to SetMouseButtonDown on invalid button {button}");
			return;
        }

		m_buttonWasDown[button] = m_buttonIsDown[button];
		m_buttonIsDown[button] = isDown;
    }

	internal void ToggleEnabled()
    {
		m_enabled = !m_enabled;
    }

	internal void SetEnabled()
	{
		m_enabled = true;
	}

	internal void SetDisabled()
	{
		m_enabled = false;
	}

	private bool IsValidButton(int button)
    {
		return button >= 0 && button <= 2;
    }

	internal bool Enabled
    {
		get { return m_enabled;  }
    }
}
