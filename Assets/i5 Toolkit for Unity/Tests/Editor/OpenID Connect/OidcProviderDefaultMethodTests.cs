using i5.Toolkit.Core.OpenIDConnectClient;
using i5.Toolkit.Core.TestHelpers;
using i5.Toolkit.Core.Utilities;
using NUnit.Framework;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine.TestTools;

namespace i5.Toolkit.Core.Tests.OpenIDConnectClient
{
    /// <summary>
    /// A hand-written provider that only implements the members that are required by the interface,
    /// i.e. it relies on the default implementation of RequestTokensAsync
    /// </summary>
    public class TokenOnlyOidcProvider : IOidcProvider
    {
        public string AccessTokenToReturn { get; set; }

        public IRestConnector RestConnector { get; set; }
        public AuthorizationFlow AuthorizationFlow { get; set; } = AuthorizationFlow.AUTHORIZATION_CODE;
        public ClientData ClientData { get; set; }

        public void OpenLoginPage(string[] scopes, string redirectUri) { }

        public string GetAuthorizationCode(Dictionary<string, string> redirectParameters)
        {
            return "myCode";
        }

        public bool ParametersContainError(Dictionary<string, string> parameters, out string errorMessage)
        {
            errorMessage = "";
            return false;
        }

        public Task<string> GetAccessTokenFromCodeAsync(string code, string redirectUri)
        {
            return Task.FromResult(AccessTokenToReturn);
        }

        public string GetAccessToken(Dictionary<string, string> redirectParameters)
        {
            return AccessTokenToReturn;
        }

        public Task<bool> CheckAccessTokenAsync(string accessToken)
        {
            return Task.FromResult(true);
        }

        public Task<IUserInfo> GetUserInfoAsync(string accessToken)
        {
            return Task.FromResult<IUserInfo>(null);
        }

        public Task<EndpointsData> InitializeEndpointsAsync()
        {
            return Task.FromResult(new EndpointsData("https://auth", "https://token", "https://userinfo"));
        }
    }

    public class OidcProviderDefaultMethodTests
    {
        [UnityTest]
        public IEnumerator RequestTokensAsync_DefaultImplementation_WrapsAccessToken()
        {
            IOidcProvider provider = new TokenOnlyOidcProvider() { AccessTokenToReturn = "myAccessToken" };

            Task<TokenRequestResult> task = provider.RequestTokensAsync("myCode", "http://127.0.0.1/");

            yield return AsyncTest.WaitForTask(task);

            Assert.IsTrue(task.Result.Success);
            Assert.AreEqual("myAccessToken", task.Result.Answer.access_token);
        }

        [UnityTest]
        public IEnumerator RequestTokensAsync_DefaultImplementationEmptyToken_ReturnsFailedResult()
        {
            IOidcProvider provider = new TokenOnlyOidcProvider() { AccessTokenToReturn = "" };

            Task<TokenRequestResult> task = provider.RequestTokensAsync("myCode", "http://127.0.0.1/");

            yield return AsyncTest.WaitForTask(task);

            Assert.IsFalse(task.Result.Success);
            Assert.AreEqual(TokenRequestErrorKind.Unknown, task.Result.ErrorKind);
        }
    }
}
