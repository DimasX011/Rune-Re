using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class RuneThirdPersonController : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 5.0f;
    public float sprintSpeed = 7.5f;
    public float jumpHeight = 1.5f;
    public float gravity = -22f;
    public float rotationSharpness = 12f;

    [Header("Camera")]
    public Transform cameraTransform;
    public float mouseSensitivity = 2.0f;
    public float cameraDistance = 5.0f;
    public float cameraHeight = 1.6f;
    public float minPitch = -25f;
    public float maxPitch = 65f;

    private CharacterController characterController;
    private Vector3 verticalVelocity;
    private float yaw;
    private float pitch = 15f;

    void Awake()
    {
        characterController = GetComponent<CharacterController>();
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
        yaw = transform.eulerAngles.y;
    }

    void Update()
    {
        if (cameraTransform == null) return;

        if (Input.GetMouseButtonDown(1))
            Cursor.lockState = CursorLockMode.Locked;
        if (Input.GetKeyDown(KeyCode.Escape))
            Cursor.lockState = CursorLockMode.None;

        if (Cursor.lockState == CursorLockMode.Locked)
        {
            yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
            pitch -= Input.GetAxis("Mouse Y") * mouseSensitivity;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        Vector3 forward = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
        Vector3 right = Quaternion.Euler(0, yaw, 0) * Vector3.right;
        Vector3 input = right * Input.GetAxisRaw("Horizontal") + forward * Input.GetAxisRaw("Vertical");
        input = Vector3.ClampMagnitude(input, 1f);

        float speed = Input.GetKey(KeyCode.LeftShift) ? sprintSpeed : moveSpeed;
        if (input.sqrMagnitude > 0.01f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(input, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation,
                rotationSharpness * Time.deltaTime);
        }

        if (characterController.isGrounded && verticalVelocity.y < 0)
            verticalVelocity.y = -2f;

        if (characterController.isGrounded && Input.GetButtonDown("Jump"))
            verticalVelocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);

        verticalVelocity.y += gravity * Time.deltaTime;
        Vector3 motion = input * speed + verticalVelocity;
        characterController.Move(motion * Time.deltaTime);
    }

    void LateUpdate()
    {
        if (cameraTransform == null) return;

        Vector3 target = transform.position + Vector3.up * cameraHeight;
        Quaternion orbit = Quaternion.Euler(pitch, yaw, 0);
        Vector3 desiredPosition = target - orbit * Vector3.forward * cameraDistance;

        if (Physics.Linecast(target, desiredPosition, out RaycastHit hit, ~0,
            QueryTriggerInteraction.Ignore))
            desiredPosition = hit.point + hit.normal * 0.2f;

        cameraTransform.position = desiredPosition;
        cameraTransform.rotation = Quaternion.LookRotation(target - desiredPosition, Vector3.up);
    }
}
