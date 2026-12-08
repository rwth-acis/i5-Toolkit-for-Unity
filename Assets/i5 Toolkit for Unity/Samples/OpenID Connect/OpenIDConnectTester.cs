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
                // only subscribe to the events if it was not yet done before, e.g. in a login attempt that is still running
                if (!isSubscribedToOidc)
                {
                    ServiceManager.GetService<OpenIDConnectService>().LoginCompleted += OpenIDConnectTester_LoginCompleted;
                    ServiceManager.GetService<OpenIDConnectService>().LoginFailed += OpenIDConnectTester_LoginFailed;
                    isSubscribedToOidc = true;
                }
                await ServiceManager.GetService<OpenIDConnectService>().OpenLoginPageAsync();
            }
        }

        private void OpenIDConnectTester_LoginFailed(object sender, LoginFailedEventArgs e)
        {
            // the error was already logged by the service; here, the app could e.g. hide a "logging in..." indicator
            i5Debug.Log("Login failed (" + e.Reason + "): " + e.Message, this);
            ServiceManager.GetService<OpenIDConnectService>().LoginCompleted -= OpenIDConnectTester_LoginCompleted;
            ServiceManager.GetService<OpenIDConnectService>().LoginFailed -= OpenIDConnectTester_LoginFailed;
            isSubscribedToOidc = false;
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
            ServiceManager.GetService<OpenIDConnectService>().LoginFailed -= OpenIDConnectTester_LoginFailed;
            isSubscribedToOidc = false;

            IUserInfo userInfo = await ServiceManager.GetService<OpenIDConnectService>().GetUserDataAsync();
            i5Debug.Log("Currently logged in user: " + userInfo.FullName
                + " (username: " + userInfo.Username + ") with the mail address " + userInfo.Email, this);
        }
    }
}