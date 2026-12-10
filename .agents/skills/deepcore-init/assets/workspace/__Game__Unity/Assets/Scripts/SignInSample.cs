using System;
using UnityEngine;
using __Game__.Client;

namespace __Game__.Unity
{
    public sealed class SignInSample : MonoBehaviour
    {
        [SerializeField] private string server = "http://127.0.0.1:5078";
        [SerializeField] private string demoRole = "11111111-1111-1111-1111-111111111111";
        private SignInClient client;
        private bool busy;
        private string status = "Sign in";

        private async void Run(bool claim)
        {
            busy = true;
            try
            {
                if (client == null) client = new SignInClient(new Uri(server));
                if (client.State == null) await client.LoginAsync(Guid.Parse(demoRole));
                var state = claim ? await client.ClaimAsync() : await client.QueryAsync();
                status = $"Days {state.UnlockedDays}/7, claimed {state.ClaimedDays}, coins {state.Coins}";
            }
            catch (Exception ex) { status = ex.Message; }
            finally { busy = false; }
        }

        private void OnGUI()
        {
            GUILayout.Label(status);
            GUI.enabled = !busy;
            if (GUILayout.Button("Query")) Run(false);
            if (GUILayout.Button("Claim")) Run(true);
            GUI.enabled = true;
        }

        private void OnDestroy() => client?.Dispose();
    }
}
