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
        public IEnumerator GetAuthorizationAnswerAsync_RedirectUriGiven_SendsRedirectUriUnchanged()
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

            Task<AbstractAuthorizationFlowAnswer> task = googleOidc.GetAuthorizationAnswerAsync("myCode", "http://127.0.0.1:52229/");

            yield return AsyncTest.WaitForTask(task);

            Assert.AreEqual("myAccessToken", task.Result.access_token);
            string body = UnityWebRequest.UnEscapeURL(Encoding.UTF8.GetString(requestBody));
            StringAssert.Contains("redirect_uri=http://127.0.0.1:52229/&", body);
            StringAssert.DoesNotContain("code?", body);
        }

        [UnityTest]
        public IEnumerator GetAuthorizationAnswerAsync_Success_ReturnsGoogleAnswerWithIdToken()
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

            Task<AbstractAuthorizationFlowAnswer> task = googleOidc.GetAuthorizationAnswerAsync("myCode", "http://127.0.0.1:52229/");

            yield return AsyncTest.WaitForTask(task);

            Assert.IsInstanceOf<GoogleAuthorizationFlowAnswer>(task.Result);
            Assert.AreEqual("myIdToken", task.Result.id_token);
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
