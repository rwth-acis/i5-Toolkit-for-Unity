using FakeItEasy;
using i5.Toolkit.Core.OpenIDConnectClient;
using i5.Toolkit.Core.TestHelpers;
using i5.Toolkit.Core.Utilities;
using NUnit.Framework;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.TestTools;

namespace i5.Toolkit.Core.Tests.OpenIDConnectClient
{
    /// <summary>
    /// Tests for the token request that is implemented in the AbstractOidcProvider.
    /// The LearningLayersOidcProvider is used as a concrete class that does not customize the request.
    /// </summary>
    public class AbstractOidcProviderTokenRequestTests
    {
        [UnityTest]
        public IEnumerator GetAuthorizationAnswerAsync_Success_ReturnsCompleteAnswer()
        {
            LearningLayersOidcProvider provider = CreateProvider();
            provider.ClientData = new ClientData("myClientId", "myClientSecret");
            ReturnsWebResponse(provider, new WebResponse<string>("json string", null, 200));
            AbstractAuthorizationFlowAnswer answer = new AbstractAuthorizationFlowAnswer()
            {
                access_token = "myAccessToken",
                refresh_token = "myRefreshToken",
                id_token = "myIdToken",
                expires_in = 3600
            };
            A.CallTo(() => provider.JsonSerializer.FromJson<AbstractAuthorizationFlowAnswer>(A<string>.Ignored))
                .Returns(answer);

            Task<AbstractAuthorizationFlowAnswer> task = provider.GetAuthorizationAnswerAsync("myCode", "http://127.0.0.1/");

            yield return AsyncTest.WaitForTask(task);

            Assert.AreSame(answer, task.Result);
            Assert.AreEqual("myRefreshToken", task.Result.refresh_token);
            Assert.AreEqual("myIdToken", task.Result.id_token);
            Assert.AreEqual(3600, task.Result.expires_in);
        }

        [UnityTest]
        public IEnumerator GetAuthorizationAnswerAsync_SendsGrantTypeCodeRedirectUriAndClientCredentialsInBody()
        {
            LearningLayersOidcProvider provider = CreateProvider();
            provider.ClientData = new ClientData("myClientId", "myClientSecret");
            string requestUri = null;
            byte[] requestBody = null;
            Dictionary<string, string> requestHeaders = null;
            A.CallTo(() => provider.RestConnector.PostAsync(A<string>.Ignored, A<byte[]>.Ignored, A<Dictionary<string, string>>.Ignored))
                .Invokes((string uri, byte[] body, Dictionary<string, string> headers) =>
                {
                    requestUri = uri;
                    requestBody = body;
                    requestHeaders = headers;
                })
                .Returns(Task.FromResult(new WebResponse<string>("json string", null, 200)));
            A.CallTo(() => provider.JsonSerializer.FromJson<AbstractAuthorizationFlowAnswer>(A<string>.Ignored))
                .Returns(new AbstractAuthorizationFlowAnswer() { access_token = "myAccessToken" });

            Task<AbstractAuthorizationFlowAnswer> task = provider.GetAuthorizationAnswerAsync("myCode", "http://127.0.0.1:1234/");

            yield return AsyncTest.WaitForTask(task);

            Assert.AreEqual("https://www.myprovider.com/token", requestUri);
            string body = UnityWebRequest.UnEscapeURL(Encoding.UTF8.GetString(requestBody));
            StringAssert.Contains("grant_type=authorization_code", body);
            StringAssert.Contains("code=myCode", body);
            StringAssert.Contains("redirect_uri=http://127.0.0.1:1234/", body);
            StringAssert.Contains("client_id=myClientId", body);
            StringAssert.Contains("client_secret=myClientSecret", body);
            Assert.AreEqual("application/x-www-form-urlencoded", requestHeaders["Content-Type"]);
        }

        [UnityTest]
        public IEnumerator GetAuthorizationAnswerAsync_NoClientData_ReturnsNull()
        {
            LearningLayersOidcProvider provider = CreateProvider();

            LogAssert.Expect(LogType.Error,
                new Regex(@"\w*No client data supplied for the OpenID Connect Client\w*"));

            Task<AbstractAuthorizationFlowAnswer> task = provider.GetAuthorizationAnswerAsync("", "");

            yield return AsyncTest.WaitForTask(task);

            Assert.IsNull(task.Result);
        }

        [UnityTest]
        public IEnumerator GetAuthorizationAnswerAsync_WebResponseFailed_ReturnsNull()
        {
            LearningLayersOidcProvider provider = CreateProvider();
            provider.ClientData = new ClientData("myClientId", "myClientSecret");
            ReturnsWebResponse(provider, new WebResponse<string>("my error", 400));

            LogAssert.Expect(LogType.Error, new Regex(@"\w*my error\w*"));

            Task<AbstractAuthorizationFlowAnswer> task = provider.GetAuthorizationAnswerAsync("", "");

            yield return AsyncTest.WaitForTask(task);

            Assert.IsNull(task.Result);
        }

        [UnityTest]
        public IEnumerator GetAuthorizationAnswerAsync_AnswerContainsError_ReturnsNullAndLogsError()
        {
            LearningLayersOidcProvider provider = CreateProvider();
            provider.ClientData = new ClientData("myClientId", "myClientSecret");
            ReturnsWebResponse(provider, new WebResponse<string>("json string", null, 200));
            A.CallTo(() => provider.JsonSerializer.FromJson<AbstractAuthorizationFlowAnswer>(A<string>.Ignored))
                .Returns(new AbstractAuthorizationFlowAnswer()
                {
                    error = "bad_verification_code",
                    error_description = "The code passed is incorrect or expired."
                });

            LogAssert.Expect(LogType.Error, new Regex(@"bad_verification_code.*The code passed is incorrect or expired"));

            Task<AbstractAuthorizationFlowAnswer> task = provider.GetAuthorizationAnswerAsync("", "");

            yield return AsyncTest.WaitForTask(task);

            Assert.IsNull(task.Result);
        }

        [UnityTest]
        public IEnumerator GetAuthorizationAnswerAsync_AnswerWithoutAccessToken_ReturnsNull()
        {
            LearningLayersOidcProvider provider = CreateProvider();
            provider.ClientData = new ClientData("myClientId", "myClientSecret");
            ReturnsWebResponse(provider, new WebResponse<string>("json string", null, 200));
            A.CallTo(() => provider.JsonSerializer.FromJson<AbstractAuthorizationFlowAnswer>(A<string>.Ignored))
                .Returns(new AbstractAuthorizationFlowAnswer() { access_token = "" });

            LogAssert.Expect(LogType.Error, new Regex(@"\w*did not contain an access token\w*"));

            Task<AbstractAuthorizationFlowAnswer> task = provider.GetAuthorizationAnswerAsync("", "");

            yield return AsyncTest.WaitForTask(task);

            Assert.IsNull(task.Result);
        }

        [UnityTest]
        public IEnumerator GetAuthorizationAnswerAsync_ParseFailed_ReturnsNull()
        {
            LearningLayersOidcProvider provider = CreateProvider();
            provider.ClientData = new ClientData("myClientId", "myClientSecret");
            ReturnsWebResponse(provider, new WebResponse<string>("json string", null, 200));
            A.CallTo(() => provider.JsonSerializer.FromJson<AbstractAuthorizationFlowAnswer>(A<string>.Ignored))
                .Returns(null);

            LogAssert.Expect(LogType.Error, new Regex(@"\w*Could not parse the token response\w*"));

            Task<AbstractAuthorizationFlowAnswer> task = provider.GetAuthorizationAnswerAsync("", "");

            yield return AsyncTest.WaitForTask(task);

            Assert.IsNull(task.Result);
        }

        [UnityTest]
        public IEnumerator GetAuthorizationAnswerAsync_TokenEndpointMissing_InitializesEndpoints()
        {
            LearningLayersOidcProvider provider = CreateProvider();
            provider.ClientData = new ClientData("myClientId", "myClientSecret");
            SetEndpoint(provider, "authorizationEndpoint", "");
            SetEndpoint(provider, "userInfoEndpoint", "");
            SetEndpoint(provider, "tokenEndpoint", "");
            A.CallTo(() => provider.RestConnector.GetAsync(A<string>.Ignored, A<Dictionary<string, string>>.Ignored))
                .Returns(new WebResponse<string>("endpoints json", null, 200));
            A.CallTo(() => provider.JsonSerializer.FromJson<EndpointsData>(A<string>.Ignored))
                .Returns(new EndpointsData("https://www.myprovider.com/discovered/auth",
                    "https://www.myprovider.com/discovered/token",
                    "https://www.myprovider.com/discovered/userinfo"));
            string requestUri = null;
            A.CallTo(() => provider.RestConnector.PostAsync(A<string>.Ignored, A<byte[]>.Ignored, A<Dictionary<string, string>>.Ignored))
                .Invokes((string uri, byte[] body, Dictionary<string, string> headers) => requestUri = uri)
                .Returns(Task.FromResult(new WebResponse<string>("json string", null, 200)));
            A.CallTo(() => provider.JsonSerializer.FromJson<AbstractAuthorizationFlowAnswer>(A<string>.Ignored))
                .Returns(new AbstractAuthorizationFlowAnswer() { access_token = "myAccessToken" });

            Task<AbstractAuthorizationFlowAnswer> task = provider.GetAuthorizationAnswerAsync("myCode", "http://127.0.0.1/");

            yield return AsyncTest.WaitForTask(task);

            Assert.AreEqual("https://www.myprovider.com/discovered/token", requestUri);
            Assert.IsNotNull(task.Result);
        }

        [UnityTest]
        public IEnumerator GetAccessTokenFromCodeAsync_AnswerReturned_ReturnsAccessToken()
        {
            LearningLayersOidcProvider provider = CreateProvider();
            provider.ClientData = new ClientData("myClientId", "myClientSecret");
            ReturnsWebResponse(provider, new WebResponse<string>("json string", null, 200));
            A.CallTo(() => provider.JsonSerializer.FromJson<AbstractAuthorizationFlowAnswer>(A<string>.Ignored))
                .Returns(new AbstractAuthorizationFlowAnswer() { access_token = "myAccessToken" });

            // the obsolete method must keep working until it is removed
#pragma warning disable CS0618
            Task<string> task = provider.GetAccessTokenFromCodeAsync("myCode", "http://127.0.0.1/");
#pragma warning restore CS0618

            yield return AsyncTest.WaitForTask(task);

            Assert.AreEqual("myAccessToken", task.Result);
        }

        private void ReturnsWebResponse(LearningLayersOidcProvider provider, WebResponse<string> response)
        {
            A.CallTo(() => provider.RestConnector.PostAsync(A<string>.Ignored, A<byte[]>.Ignored, A<Dictionary<string, string>>.Ignored))
                .Returns(Task.FromResult(response));
        }

        private void SetEndpoint(LearningLayersOidcProvider provider, string fieldName, string value)
        {
            typeof(AbstractOidcProvider).GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(provider, value);
        }

        private LearningLayersOidcProvider CreateProvider()
        {
            LearningLayersOidcProvider provider = new LearningLayersOidcProvider();
            provider.RestConnector = A.Fake<IRestConnector>();
            provider.JsonSerializer = A.Fake<IJsonSerializer>();
            provider.Browser = A.Fake<IBrowser>();
            SetEndpoint(provider, "authorizationEndpoint", "https://www.myprovider.com/auth");
            SetEndpoint(provider, "userInfoEndpoint", "https://www.myprovider.com/userInfo");
            SetEndpoint(provider, "tokenEndpoint", "https://www.myprovider.com/token");
            return provider;
        }
    }
}
