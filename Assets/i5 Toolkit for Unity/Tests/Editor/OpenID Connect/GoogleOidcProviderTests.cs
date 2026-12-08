using FakeItEasy;
using i5.Toolkit.Core.OpenIDConnectClient;
using i5.Toolkit.Core.TestHelpers;
using i5.Toolkit.Core.Utilities;
using NUnit.Framework;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using UnityEngine.Networking;
using UnityEngine.TestTools;

namespace i5.Toolkit.Core.Tests.OpenIDConnectClient
{
    public class GoogleOidcProviderTests
    {
        [Test]
        public void OpenLoginPage_RedirectUriGiven_RedirectUriUnchanged()
        {
            GoogleOidcProvider googleOidc = CreateProvider();
            googleOidc.ClientData = new ClientData("myClientId", "myClientSecret");
            string openedUri = null;
            A.CallTo(() => googleOidc.Browser.OpenURL(A<string>.Ignored))
                .Invokes((string uri) => openedUri = uri);

            googleOidc.OpenLoginPage(new string[] { "openid" }, "http://127.0.0.1:52229/");

            StringAssert.Contains("&redirect_uri=http://127.0.0.1:52229/&", openedUri);
            StringAssert.DoesNotContain("code?", openedUri);
        }

        [UnityTest]
        public IEnumerator RequestTokensAsync_RedirectUriGiven_SendsRedirectUriUnchanged()
        {
            GoogleOidcProvider googleOidc = CreateProvider();
            googleOidc.ClientData = new ClientData("myClientId", "myClientSecret");
            byte[] requestBody = null;
            A.CallTo(() => googleOidc.RestConnector.PostAsync(A<string>.Ignored, A<byte[]>.Ignored, A<Dictionary<string, string>>.Ignored))
                .Invokes((string uri, byte[] body, Dictionary<string, string> headers) => requestBody = body)
                .Returns(Task.FromResult(new WebResponse<string>("json string", null, 200)));
            GoogleAuthorizationFlowAnswer answer = new GoogleAuthorizationFlowAnswer();
            answer.access_token = "myAccessToken";
            A.CallTo(() => googleOidc.JsonSerializer.FromJson<GoogleAuthorizationFlowAnswer>(A<string>.Ignored))
                .Returns(answer);

            Task<TokenRequestResult> task = googleOidc.RequestTokensAsync("myCode", "http://127.0.0.1:52229/");

            yield return AsyncTest.WaitForTask(task);

            Assert.IsTrue(task.Result.Success);
            Assert.AreEqual("myAccessToken", task.Result.Answer.access_token);
            string body = UnityWebRequest.UnEscapeURL(Encoding.UTF8.GetString(requestBody));
            StringAssert.Contains("redirect_uri=http://127.0.0.1:52229/&", body);
            StringAssert.DoesNotContain("code?", body);
        }

        [UnityTest]
        public IEnumerator RequestTokensAsync_Success_ReturnsGoogleAnswerWithIdToken()
        {
            GoogleOidcProvider googleOidc = CreateProvider();
            googleOidc.ClientData = new ClientData("myClientId", "myClientSecret");
            A.CallTo(() => googleOidc.RestConnector.PostAsync(A<string>.Ignored, A<byte[]>.Ignored, A<Dictionary<string, string>>.Ignored))
                .Returns(Task.FromResult(new WebResponse<string>("json string", null, 200)));
            GoogleAuthorizationFlowAnswer answer = new GoogleAuthorizationFlowAnswer();
            answer.access_token = "myAccessToken";
            answer.id_token = "myIdToken";
            A.CallTo(() => googleOidc.JsonSerializer.FromJson<GoogleAuthorizationFlowAnswer>(A<string>.Ignored))
                .Returns(answer);

            Task<TokenRequestResult> task = googleOidc.RequestTokensAsync("myCode", "http://127.0.0.1:52229/");

            yield return AsyncTest.WaitForTask(task);

            Assert.IsTrue(task.Result.Success);
            Assert.IsInstanceOf<GoogleAuthorizationFlowAnswer>(task.Result.Answer);
            Assert.AreEqual("myIdToken", task.Result.Answer.id_token);
        }

        [UnityTest]
        public IEnumerator GetUserInfoAsync_WebResponseSuccessful_ReturnsGoogleUserInfo()
        {
            GoogleOidcProvider googleOidc = CreateProvider();
            googleOidc.JsonSerializer = new JsonUtilityAdapter();
            string json = "{\"sub\":\"1234567890\",\"name\":\"Test User\",\"given_name\":\"Test\",\"family_name\":\"User\",\"email\":\"t@x.org\",\"email_verified\":true}";
            A.CallTo(() => googleOidc.RestConnector.GetAsync(A<string>.Ignored, A<Dictionary<string, string>>.Ignored))
                .Returns(new WebResponse<string>(json, null, 200));

            Task<IUserInfo> task = googleOidc.GetUserInfoAsync("token");

            yield return AsyncTest.WaitForTask(task);

            Assert.IsInstanceOf<GoogleUserInfo>(task.Result);
            Assert.AreEqual("Test User", task.Result.Username);
            Assert.AreEqual("Test User", task.Result.FullName);
            Assert.AreEqual("t@x.org", task.Result.Email);
            Assert.AreEqual("1234567890", task.Result.Subject);
            Assert.IsTrue(((GoogleUserInfo)task.Result).EmailVerified);
        }

        private GoogleOidcProvider CreateProvider()
        {
            GoogleOidcProvider googleOidc = new GoogleOidcProvider();
            googleOidc.RestConnector = A.Fake<IRestConnector>();
            googleOidc.JsonSerializer = A.Fake<IJsonSerializer>();
            googleOidc.Browser = A.Fake<IBrowser>();
            SetEndpoint(googleOidc, "authorizationEndpoint", "https://accounts.google.com/auth");
            SetEndpoint(googleOidc, "tokenEndpoint", "https://accounts.google.com/token");
            SetEndpoint(googleOidc, "userInfoEndpoint", "https://accounts.google.com/userinfo");
            return googleOidc;
        }

        private void SetEndpoint(GoogleOidcProvider provider, string fieldName, string value)
        {
            typeof(AbstractOidcProvider).GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(provider, value);
        }
    }
}
