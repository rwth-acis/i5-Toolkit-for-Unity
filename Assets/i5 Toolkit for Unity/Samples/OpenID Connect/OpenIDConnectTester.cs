using i5.Toolkit.Core.ServiceCore;
using i5.Toolkit.Core.Utilities;
using System.Threading.Tasks;
using UnityEngine;

namespace i5.Toolkit.Core.OpenIDConnectClient
{
    public class OpenIDConnectTester : MonoBehaviour
    {
        private bool isSubscribedToOidc = false;

        // Update is called once per frame
        private async Task Update()
        {
            if (Input.GetKeyDown(KeyCode.F5))
            {
                // only subscribe to the event if it was not yet done before, e.g. in a failed login attempt
                if (!isSubscribedToOidc)
                {
                    ServiceManager.GetService<OpenIDConnectService>().LoginCompleted += OpenIDConnectTester_LoginCompleted;
                    isSubscribedToOidc = true;
                }
                await ServiceManager.GetService<OpenIDConnectService>().OpenLoginPageAsync();
            }
        }

        private async void OpenIDConnectTester_LoginCompleted(object sender, LoginCompletedEventArgs e)
        {
            i5Debug.Log("Login completed", this);
            // do not log the token values themselves, they are credentials
            i5Debug.Log("Access token received (length " + e.Tokens.AccessToken.Length + "), expires at (UTC): "
                + (e.Tokens.ExpiresAt?.ToString("u") ?? "unknown"), this);
            i5Debug.Log("ID token received: " + (e.Tokens.IdToken != null)
                + ", refresh token received: " + (e.Tokens.RefreshToken != null), this);
            ServiceManager.GetService<OpenIDConnectService>().LoginCompleted -= OpenIDConnectTester_LoginCompleted;
            isSubscribedToOidc = false;

            IUserInfo userInfo = await ServiceManager.GetService<OpenIDConnectService>().GetUserDataAsync();
            i5Debug.Log("Currently logged in user: " + userInfo.FullName
                + " (username: " + userInfo.Username + ") with the mail address " + userInfo.Email, this);
        }
    }
}