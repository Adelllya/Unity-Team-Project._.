using SunfallHaven.Core;
using UnityEngine;

/// Simple CharacterController walker.
/// Input goes through SunfallHaven.Core.GameInput, so it works with the Input System
/// (the project's active input handler) and with the legacy Input Manager.
/// WASD can be combined (diagonals are normalised), LeftShift sprints, Space jumps.
[RequireComponent(typeof(CharacterController))]
public class CharacterMovement : MonoBehaviour {
	[SerializeField] float speed = 7f;
	[SerializeField] float sprintMultiplier = 2f;
	[SerializeField] float jumpSpeed = 7f;
	[SerializeField] float gravity = 15f;
	[Tooltip("0 = no steering in the air, 1 = full control.")]
	[SerializeField, Range(0f, 1f)] float airControl = 0.6f;

	CharacterController controller;
	Vector3 horizontalVelocity;
	float verticalVelocity;

	void Start () {
		controller = GetComponent<CharacterController>();
	}

	void Update () {
		Vector2 input = GameInput.Move;
		Vector3 wish = transform.forward * input.y + transform.right * input.x;
		float currentSpeed = speed * (GameInput.SprintHeld ? sprintMultiplier : 1f);
		Vector3 target = Vector3.ClampMagnitude(wish, 1f) * currentSpeed;

		if (controller.isGrounded) {
			horizontalVelocity = target;
			verticalVelocity = -1f; // keeps the controller snapped to slopes
			if (GameInput.JumpPressed) {
				verticalVelocity = jumpSpeed;
			}
		}
		else {
			horizontalVelocity = Vector3.Lerp(horizontalVelocity, target, airControl * 4f * Time.deltaTime);
			verticalVelocity = Mathf.Max(verticalVelocity - gravity * Time.deltaTime, -gravity * 3f);
		}

		controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * Time.deltaTime);
	}
}
