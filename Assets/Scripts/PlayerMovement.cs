using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement : NetworkBehaviour
{
    [Header("Ustawienia Ruchu")]
    public float moveSpeed = 5f;

    [Header("Punkty Gracza")]
    public int score = 0; // <--- Ta zmienna naprawia błąd w ScoreUI

    [Header("Referencje")]
    public Joystick joystick;

    private Rigidbody2D rb;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.gravityScale = 0f; // Wyłączamy grawitację dla widoku top-down
        }
    }

    private void Start()
    {
        // Jeśli joystick nie jest podpięty w Inspectorze, znajdź go na scenie:
        if (joystick == null)
        {
            joystick = FindFirstObjectByType<Joystick>();
        }
    }

    public override void OnNetworkSpawn()
    {
        // Wykonuje się tylko dla WŁAŚCICIELA postaci po połączeniu z siecią:
        if (!IsOwner) return;

        // Rozstawienie graczy w sieci:
        if (IsHost)
            transform.position = new Vector3(-2f, 0f, 0f);
        else
            transform.position = new Vector3(2f, 0f, 0f);

        // Znajdź joystick dla lokalnego gracza:
        if (joystick == null)
        {
            joystick = FindFirstObjectByType<Joystick>();
        }

        // Przypięcie kamery do naszej postaci:
        if (Camera.main != null)
        {
            Camera.main.transform.SetParent(transform);
            Camera.main.transform.localPosition = new Vector3(0, 0, -10f);
        }
    }

    private void Update()
    {
        // KLUCZOWA ZMIANA: Zezwalamy na ruch, jeśli gramy offline (IsSpawned = false)
        // ALBO jeśli gramy w sieci i to jest NASZA postać (IsOwner = true).
        // Blokujemy ruch TYLKO dla cudzych postaci w multiplayerze.
        if (IsSpawned && !IsOwner) return;

        Vector2 input = Vector2.zero;

        // 1. Odczyt z joysticka ekranowego (myszka/palec):
        if (joystick != null)
        {
            input.x = joystick.Horizontal;
            input.y = joystick.Vertical;
        }

        // 2. Odczyt z klawiatury WASD (nadpisuje joystick, jeśli wciśniesz klawisz):
        if (Keyboard.current != null)
        {
            Vector2 keyInput = Vector2.zero;

            if (Keyboard.current.aKey.isPressed) keyInput.x -= 1f;
            if (Keyboard.current.dKey.isPressed) keyInput.x += 1f;
            if (Keyboard.current.sKey.isPressed) keyInput.y -= 1f;
            if (Keyboard.current.wKey.isPressed) keyInput.y += 1f;

            if (keyInput != Vector2.zero)
            {
                input = keyInput;
            }
        }

        // Normalizacja (aby nie poruszać się szybciej po skosie):
        if (input.sqrMagnitude > 1f)
        {
            input = input.normalized;
        }

        // Zastosowanie ruchu:
        if (rb != null)
        {
            rb.linearVelocity = input * moveSpeed;
        }
        else
        {
            transform.position += (Vector3)(input * moveSpeed * Time.deltaTime);
        }
    }
}