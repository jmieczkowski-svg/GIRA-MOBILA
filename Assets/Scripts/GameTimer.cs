using UnityEngine;
using TMPro;
using Unity.Netcode;

public class GameTimer : MonoBehaviour
{
    public float timeLeft = 120f;
    public TMP_Text timerText;

    private bool roundFinished;

    void Update()
    {
        if (roundFinished) return;

        if (timeLeft > 0)
        {
            timeLeft -= Time.deltaTime;

            if (timeLeft < 0)
                timeLeft = 0;

            int minutes = Mathf.FloorToInt(timeLeft / 60);
            int seconds = Mathf.FloorToInt(timeLeft % 60);

            timerText.text = string.Format("{0:00}:{1:00}", minutes, seconds);

            if (timeLeft <= 0)
            {
                roundFinished = true;
                bool networkSessionActive = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
                if (!networkSessionActive)
                {
                    GameUIFlow uiFlow = FindFirstObjectByType<GameUIFlow>();
                    if (uiFlow != null) uiFlow.ShowResultsScreen();
                }
            }
        }
    }

    public void ResetTimer(float duration)
    {
        timeLeft = duration;
        roundFinished = false;
        if (timerText != null)
        {
            int minutes = Mathf.FloorToInt(timeLeft / 60f);
            int seconds = Mathf.FloorToInt(timeLeft % 60f);
            timerText.text = string.Format("{0:00}:{1:00}", minutes, seconds);
        }
    }
}
