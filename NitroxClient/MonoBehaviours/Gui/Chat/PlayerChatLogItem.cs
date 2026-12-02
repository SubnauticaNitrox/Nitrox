using NitroxClient.GameLogic.ChatUI;
using TMPro;
using UnityEngine;

namespace NitroxClient.MonoBehaviours.Gui.Chat
{
    public class PlayerChatLogItem : MonoBehaviour
    {
        private TMP_Text playerName;
        private TMP_Text time;
        private TMP_Text message;

        private void SetupComponents()
        {
            TMP_Text[] textFields = gameObject.GetComponentsInChildren<TMP_Text>();
            playerName = textFields[0];
            time = textFields[1];
            message = textFields[2];
        }

        public void ApplyOnPrefab(ChatLogEntry chatLogEntry)
        {
            if (playerName == null)
            {
                SetupComponents();
            }

            playerName.text = chatLogEntry.PlayerName;
            playerName.color = chatLogEntry.PlayerColor;
            time.text = chatLogEntry.Time;
            message.text = chatLogEntry.MessageText;
            gameObject.SetActive(true);
        }
    }
}
