using UnityEngine;
using UnityEngine.EventSystems;

public class IsometricCameraController : MonoBehaviour, IDragHandler, IPointerDownHandler, IScrollHandler
{
    [Header("Ссылки")]
    [SerializeField] private Camera targetCamera;

    [Header("Настройки перемещения")]
    [SerializeField] private float moveSpeed = 10f;
    [SerializeField] private Vector2 minPosition = new Vector2(-20f, -20f);
    [SerializeField] private Vector2 maxPosition = new Vector2(20f, 20f);

    [Header("Настройки масштабирования")]
    [SerializeField] private float zoomSpeed = 5f;
    [SerializeField] private float minZoom = 5f;
    [SerializeField] private float maxZoom = 30f;
    [SerializeField] private float pinchZoomSpeed = 2f;

    [Header("Настройки UI")]
    [SerializeField] private bool blockUIEvents = true;

    private Vector3 dragStartPosition;
    private Vector3 cameraStartPosition;
    private bool isDragging = false;
    private float currentZoom;
    private float lastTouchDistance;
    private bool isPinching = false;

    // Кешируем позицию камеры для более плавного движения
    private Vector3 targetPosition;

    private void Start()
    {
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
            if (targetCamera == null)
            {
                Debug.LogError("Не найдена камера! Назначьте её в инспекторе.");
                enabled = false;
                return;
            }
        }

        if (!targetCamera.orthographic)
        {
            Debug.LogWarning("Камера не ортографическая. Рекомендуется использовать Orthographic камеру для изометрического вида.");
        }

        currentZoom = targetCamera.orthographicSize;
        currentZoom = Mathf.Clamp(currentZoom, minZoom, maxZoom);
        targetCamera.orthographicSize = currentZoom;
        targetPosition = targetCamera.transform.position;
    }

    private void Update()
    {
        // Обработка мыши вне UI
        if (!EventSystem.current.IsPointerOverGameObject())
        {
            // Масштабирование колесом мыши
            float scrollWheel = Input.GetAxis("Mouse ScrollWheel");
            if (scrollWheel != 0)
            {
                ZoomCamera(-scrollWheel * zoomSpeed);
            }

            // Перемещение по средней кнопке мыши
            if (Input.GetMouseButtonDown(2))
            {
                isDragging = true;
                dragStartPosition = Input.mousePosition;
                cameraStartPosition = targetCamera.transform.position;
            }
            else if (Input.GetMouseButtonUp(2))
            {
                isDragging = false;
            }

            if (isDragging && Input.GetMouseButton(2))
            {
                Vector3 currentMousePos = Input.mousePosition;
                Vector3 delta = currentMousePos - dragStartPosition;
                MoveCamera(delta);
                dragStartPosition = currentMousePos;
            }
        }

        // Мобильное управление
        HandlePinchZoom();

        // Плавно применяем позицию камеры (для устранения рывков)
        targetCamera.transform.position = Vector3.Lerp(targetCamera.transform.position, targetPosition, 0.5f);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!isDragging) return;

        Vector3 delta = (Vector3)eventData.position - dragStartPosition;
        MoveCamera(delta);
        dragStartPosition = eventData.position;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        isDragging = true;
        dragStartPosition = eventData.position;
        cameraStartPosition = targetCamera.transform.position;
    }

    public void OnScroll(PointerEventData eventData)
    {
        float scrollDelta = eventData.scrollDelta.y;
        if (scrollDelta != 0)
        {
            ZoomCamera(-scrollDelta * zoomSpeed);
        }
    }

    private void MoveCamera(Vector3 screenDelta)
    {
        if (targetCamera == null) return;

        screenDelta = -screenDelta;
        // Получаем текущий размер камеры для правильного пересчета
        float orthoSize = targetCamera.orthographicSize;

        // Вычисляем коэффициент масштабирования (чем ближе камера - тем меньше движение)
        //float scaleFactor = orthoSize / 10f;

        // Преобразуем экранное смещение в мировое
        // Используем ScreenToWorldPoint для более точного преобразования
        Vector3 worldDelta = Vector3.zero;

        // Берем точки на разной глубине для расчета смещения
        Vector3 screenPoint1 = new Vector3(0, 0, targetCamera.nearClipPlane + 1);
        Vector3 screenPoint2 = new Vector3(screenDelta.x, screenDelta.y, targetCamera.nearClipPlane + 1);

        Vector3 worldPoint1 = targetCamera.ScreenToWorldPoint(screenPoint1);
        Vector3 worldPoint2 = targetCamera.ScreenToWorldPoint(screenPoint2);

        worldDelta = worldPoint2 - worldPoint1;
        worldDelta.y = 0; // Игнорируем вертикальное движение

        // Применяем скорость и масштаб
        float moveMultiplier = moveSpeed * 0.01f /*scaleFactor*/;
        worldDelta *= moveMultiplier;

        // Получаем новую позицию
        Vector3 newPosition = targetPosition + worldDelta;

        // Ограничиваем позицию
        newPosition.x = Mathf.Clamp(newPosition.x, minPosition.x, maxPosition.x);
        newPosition.z = Mathf.Clamp(newPosition.z, minPosition.y, maxPosition.y);

        targetPosition = newPosition;
    }

    private void ZoomCamera(float delta)
    {
        if (targetCamera == null) return;

        currentZoom += delta;
        currentZoom = Mathf.Clamp(currentZoom, minZoom, maxZoom);
        targetCamera.orthographicSize = currentZoom;
    }

    private void HandlePinchZoom()
    {
        if (Input.touchCount != 2)
        {
            isPinching = false;
            return;
        }

        Touch touch1 = Input.GetTouch(0);
        Touch touch2 = Input.GetTouch(1);

        if (blockUIEvents && (EventSystem.current.IsPointerOverGameObject(touch1.fingerId) ||
                              EventSystem.current.IsPointerOverGameObject(touch2.fingerId)))
        {
            return;
        }

        if (touch1.phase == TouchPhase.Began || touch2.phase == TouchPhase.Began)
        {
            isPinching = true;
            lastTouchDistance = Vector2.Distance(touch1.position, touch2.position);
            return;
        }

        if (isPinching && (touch1.phase == TouchPhase.Moved || touch2.phase == TouchPhase.Moved))
        {
            float currentDistance = Vector2.Distance(touch1.position, touch2.position);
            float deltaDistance = currentDistance - lastTouchDistance;

            ZoomCamera(-deltaDistance * pinchZoomSpeed * Time.deltaTime * 5f);

            lastTouchDistance = currentDistance;
        }
    }

    public void SetCameraPosition(Vector3 position)
    {
        position.x = Mathf.Clamp(position.x, minPosition.x, maxPosition.x);
        position.z = Mathf.Clamp(position.z, minPosition.y, maxPosition.y);
        targetPosition = position;
        targetCamera.transform.position = position;
    }

    public void SetZoom(float zoom)
    {
        currentZoom = Mathf.Clamp(zoom, minZoom, maxZoom);
        targetCamera.orthographicSize = currentZoom;
    }

    public float GetZoom()
    {
        return currentZoom;
    }

    public Vector3 GetCameraPosition()
    {
        return targetCamera.transform.position;
    }

    public void ResetCamera()
    {
        Vector3 centerPosition = new Vector3(
            (minPosition.x + maxPosition.x) / 2,
            targetCamera.transform.position.y,
            (minPosition.y + maxPosition.y) / 2
        );
        SetCameraPosition(centerPosition);
        SetZoom((minZoom + maxZoom) / 2);
    }

    private void OnDrawGizmosSelected()
    {
        if (targetCamera == null) return;

        Gizmos.color = Color.yellow;
        Vector3 center = new Vector3(
            (minPosition.x + maxPosition.x) / 2,
            targetCamera.transform.position.y,
            (minPosition.y + maxPosition.y) / 2
        );
        Vector3 size = new Vector3(
            maxPosition.x - minPosition.x,
            0.1f,
            maxPosition.y - minPosition.y
        );
        Gizmos.DrawWireCube(center, size);
    }
}