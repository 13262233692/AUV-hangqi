using UnityEngine;

namespace AUV.Simulation
{
    public class CameraController : MonoBehaviour
    {
        [Header("跟踪设置")]
        public Transform target;
        public bool followTarget = true;
        public Vector3 offset = new Vector3(0f, 15f, 20f);
        public float smoothSpeed = 5f;

        [Header("自由模式")]
        public float moveSpeed = 10f;
        public float fastMoveSpeed = 20f;
        public float lookSpeed = 2f;

        private float yaw;
        private float pitch;
        private bool isFreeMode;
        private Vector3 freePosition;

        private void Start()
        {
            if (target == null)
            {
                AUVController auv = FindObjectOfType<AUVController>();
                if (auv != null)
                {
                    target = auv.transform;
                }
            }

            freePosition = transform.position;
            yaw = transform.eulerAngles.y;
            pitch = transform.eulerAngles.x;
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Space))
            {
                isFreeMode = !isFreeMode;
                if (!isFreeMode && target != null)
                {
                    freePosition = transform.position;
                }
            }

            if (isFreeMode)
            {
                HandleFreeCamera();
            }
            else if (followTarget && target != null)
            {
                HandleFollowCamera();
            }
        }

        private void HandleFollowCamera()
        {
            Vector3 desiredPosition = target.position + offset;
            Vector3 smoothedPosition = Vector3.Lerp(transform.position, desiredPosition, smoothSpeed * Time.deltaTime);
            transform.position = smoothedPosition;

            transform.LookAt(target.position);
        }

        private void HandleFreeCamera()
        {
            if (Input.GetMouseButton(1))
            {
                yaw += Input.GetAxis("Mouse X") * lookSpeed;
                pitch -= Input.GetAxis("Mouse Y") * lookSpeed;
                pitch = Mathf.Clamp(pitch, -89f, 89f);
                
                transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            }

            float currentSpeed = Input.GetKey(KeyCode.LeftShift) ? fastMoveSpeed : moveSpeed;
            
            Vector3 moveDir = Vector3.zero;
            
            if (Input.GetKey(KeyCode.W)) moveDir += transform.forward;
            if (Input.GetKey(KeyCode.S)) moveDir -= transform.forward;
            if (Input.GetKey(KeyCode.A)) moveDir -= transform.right;
            if (Input.GetKey(KeyCode.D)) moveDir += transform.right;
            if (Input.GetKey(KeyCode.Q)) moveDir -= transform.up;
            if (Input.GetKey(KeyCode.E)) moveDir += transform.up;

            if (moveDir.magnitude > 0.1f)
            {
                freePosition += moveDir.normalized * currentSpeed * Time.deltaTime;
                transform.position = freePosition;
            }
        }

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
            isFreeMode = false;
        }

        public void ToggleFreeMode()
        {
            isFreeMode = !isFreeMode;
        }
    }
}
