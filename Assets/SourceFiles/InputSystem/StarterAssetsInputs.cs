using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StarterAssets
{
	public class StarterAssetsInputs : MonoBehaviour
	{
		[Header("Character Input Values")]
		public Vector2 move;
		public Vector2 look;
		public bool jumpPressed;
		public bool jumpHeld;
		public bool sprint;
		public bool dashPressed;

		[Header("Movement Settings")]
		public bool analogMovement;

		[Header("Mouse Cursor Settings")]
		public bool cursorLocked = true;
		public bool cursorInputForLook = true;

		private bool _jumpWasHeldLastFrame;

		private void LateUpdate()
		{
			jumpPressed = false;
			dashPressed = false;
		}

		public void OnMove(InputAction.CallbackContext context)
		{
			move = context.ReadValue<Vector2>();
		}

		public void OnLook(InputAction.CallbackContext context)
		{
			if (!cursorInputForLook) return;

			look = context.ReadValue<Vector2>();
		}

		public void OnJump(InputAction.CallbackContext context)
		{
			if (context.started)
			{
				jumpPressed = true;
				jumpHeld = true;
			}

			if (context.canceled)
			{
				jumpHeld = false;
			}
		}

		public void OnSprint(InputAction.CallbackContext context)
		{
			sprint = context.ReadValueAsButton();
		}

		public void OnDash(InputAction.CallbackContext context)
		{
			if (context.started)
			{
				dashPressed = true;
			}
		}

		private void Awake()
		{
			SetCursorState(cursorLocked);
			Cursor.visible = false;
		}

		private void OnApplicationFocus(bool hasFocus)
		{
			SetCursorState(cursorLocked);
		}

		private void SetCursorState(bool newState)
		{
			Cursor.lockState = newState ? CursorLockMode.Locked : CursorLockMode.None;
			Cursor.visible = !newState;  
		}
	}
}