using i5.Toolkit.Core.OpenIDConnectClient;
using i5.Toolkit.Core.ServiceCore;
using i5.Toolkit.Core.Utilities;
using UnityEngine;

namespace i5.Toolkit.Core.Examples.OpenIDConnectClient
{
    public class MultiProviderTester : MonoBehaviour
    {
        private async void Update()
        {
            if (Input.GetKeyDown(KeyCode.F1))
            {
                // learning layers login
                await LogInAsync(ServiceManager.GetService<LearningLayersOidcService>(), "Learning Layers");
            }
            else if (Input.GetKeyDown(KeyCode.F2))
            {
                if (ServiceManager.GetService<LearningLayersOidcService>().IsLoggedIn)
                {
                    IUserInfo info = await ServiceManager.GetService<LearningLayersOidcService>().GetUserDataAsync();
                    i5Debug.Log("Logged in user at Learning Layers: " + info.Username, this);
                }
                else
                {
                    i5Debug.Log("Cannot get user info because you are not logged in. Press F1 to log in at Learning Layers.", this);
                }
            }
            else if (Input.GetKeyDown(KeyCode.F3))
            {
                // github login
                await LogInAsync(ServiceManager.GetService<GitHubOidcService>(), "GitHub");
            }
            else if (Input.GetKeyDown(KeyCode.F4))
            {
                if (ServiceManager.GetService<GitHubOidcService>().IsLoggedIn)
                {
                    IUserInfo info = await ServiceManager.GetService<GitHubOidcService>().GetUserDataAsync();
                    i5Debug.Log("Logged in user at GitHub: " + info.Username, this);
                }
                else
                {
                    i5Debug.Log("Cannot get user info because you are not logged in. Press F3 to log in at GitHub.", this);
                }
            }
        }

        private async System.Threading.Tasks.Task LogInAsync(IOpenIDConnectService service, string providerName)
        {
            LoginResult result = await service.LoginAsync();
            if (!result.Success)
            {
                i5Debug.Log("Login at " + providerName + " failed (" + result.Failure.Reason + "): " + result.Failure.Message, this);
                return;
            }

            i5Debug.Log("Login at " + providerName + " completed", this);
            IUserInfo userInfo = await service.GetUserDataAsync();
            i5Debug.Log("Currently logged in user: " + userInfo.FullName
                + " (username: " + userInfo.Username + ") with the mail address " + userInfo.Email, this);
        }
    }
}