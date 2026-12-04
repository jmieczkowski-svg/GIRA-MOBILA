using UnityEngine;
using TMPro;
using Unity.Netcode;

public class GameTimer : MonoBehaviour
{
    public float timeLeft = 120f;
    public TMP_Text timerText;

    private bool offlineRoundFinished;

    void Update()
    {
        bool networkActive = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
        if (networkActive)
        {
            PlayerMovement hostPlayer = PlayerMovement.FindHostPlayer();
            if (hostPlayer == null) return;
            if (NetworkManager.Singleton.IsServer && hostPlayer.RoundState.Value == 1)
            {
                timeLeft = Mathf.Max(0f, hostPlayer.RoundTimeLeft.Value - Time.deltaTime);
                hostPlayer.SetRoundTimeOnServer(timeLeft);
                if (timeLeft <= 0f)
                {
                    hostPlayer.FinishRoundOnServer();
                    GameUIFlow uiFlow = FindFirstObjectByType<GameUIFlow>();
                    if (uiFlow != null) uiFlow.ShowResultsScreen();
                }
            }
            DisplayTime(hostPlayer.RoundTimeLeft.Value);
            return;
        }

        if (offlineRoundFinished) return;
        timeLeft = Mathf.Max(0f, timeLeft - Time.deltaTime);
        DisplayTime(timeLeft);
        if (timeLeft <= 0f)
        {
            offlineRoundFinished = true;
            GameUIFlow uiFlow = FindFirstObjectByType<GameUIFlow>();
            if (uiFlow != null) uiFlow.ShowResultsScreen();
        }
    }

    public void ResetTimer(float duration)
    {
        timeLeft = duration;
        offlineRoundFinished = false;
        DisplayTime(timeLeft);
    }

    private void DisplayTime(float secondsLeft)
    {
        if (timerText == null) return;
        int minutes = Mathf.FloorToInt(secondsLeft / 60f);
        int seconds = Mathf.FloorToInt(secondsLeft % 60f);
        timerText.text = string.Format("{0:00}:{1:00}", minutes, seconds);
    }
}
