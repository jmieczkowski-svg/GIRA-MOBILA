using UnityEngine;
using TMPro; // Przywrócona prawidłowo biblioteka tekstowa
using Unity.Netcode; // Dodana obsługa sieci

public class ScoreUI : MonoBehaviour
{
    // Usunąłem publiczną referencję do playerScore, bo skrypt sam go teraz znajdzie
    public TMP_Text scoreText;

    // Zakładam, że punkty są (lub będą) w PlayerMovement. 
    // Jeśli są w innym skrypcie na postaci, podmień PlayerMovement na nazwę tamtego skryptu.
    private PlayerMovement localPlayer;

    void Update()
    {
        // 1. Oczekiwanie na dołączenie do sieci - szukanie lokalnego gracza
        if (localPlayer == null)
        {
            PlayerMovement[] players = FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None);

            foreach (PlayerMovement p in players)
            {
                // IsOwner sprawdza, czy ta konkretna postać należy do naszego komputera/telefonu
                if (!p.IsSpawned || p.IsOwner)
                {
                    localPlayer = p;
                    break;
                }
            }

            // Przerywamy, jeśli nasz gracz jeszcze się nie pojawił
            if (localPlayer == null) return;
        }

        // 2. The score component replicates from server to every connected player.
        PlayerScore score = localPlayer.GetComponent<PlayerScore>();
        if (score != null && scoreText != null) scoreText.text = "Player 1: " + score.score;
    }
}
