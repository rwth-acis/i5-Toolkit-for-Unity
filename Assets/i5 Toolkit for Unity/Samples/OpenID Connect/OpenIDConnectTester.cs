using i5.Toolkit.Core.ServiceCore;
using i5.Toolkit.Core.Utilities;
using UnityEngine;

namespace i5.Toolkit.Core.OpenIDConnectClient
{
    public class OpenIDConnectTester : MonoBehaviour
    {
        private OpenIDConnectService oidc;

        // the bootstrapper registers the service in its own Start method; the order of the Start methods is undefined
        // therefore, subscribe as soon as the service exists
        private void SubscribeIfPossible()
        {
            // the events are state-change notifications: they are raised for every login, even if nobody awaits it
            if (oidc == null && ServiceManager.ServiceExists<OpenIDConnectService>())
            {
                oidc = ServiceManager.GetService<OpenIDConnectService>();
                oidc.LoginCompleted += OnLoginCompleted;
            }
        }

        private void OnDestroy()
        {
            if (oidc != null)
            {
                oidc.LoginCompleted -= OnLoginCompleted;
                oidc = null;
            }
        }

        // Update is called once per frame
        private async void Update()
        {
            SubscribeIfPossible();
            if (Input.GetKeyDown(KeyCode.F5))
            {
                OpenIDConnectService service = ServiceManager.GetService<OpenIDConnectService>();
                // one call runs the whole login; it never throws and always returns a result
                LoginResult result = await service.LoginAsync();
                if (result.Success)
                {
                    // do not log the token values themselves, they are credentials
                    i5Debug.Log("Access token received (length " + result.Tokens.AccessToken.Length + "), expires at (UTC): "
                        + (result.Tokens.ExpiresAt?.ToString("u") ?? "unknown"), this);
                    i5Debug.Log("ID token received: " + (result.Tokens.IdToken != null)
                        + ", refresh token received: " + (result.Tokens.RefreshToken != null), this);

                    IUserInfo userInfo = await service.GetUserDataAsync();
                    i5Debug.Log("Currently logged in user: " + userInfo.FullName
                        + " (username: " + userInfo.Username + ") with the mail address " + userInfo.Email, this);
                }
                else
                {
                    // the error was already logged by the service
                    i5Debug.Log("Login failed (" + result.Failure.Reason + "): " + result.Failure.Message, this);
                }
            }
            else if (Input.GetKeyDown(KeyCode.Escape))
            {
                // ends a pending login with LoginFailureReason.Cancelled
                ServiceManager.GetService<OpenIDConnectService>().CancelLogin();
            }
        }

        private void OnLoginCompleted(object sender, LoginCompletedEventArgs e)
        {
            i5Debug.Log("Login completed", this);
        }
    }
}