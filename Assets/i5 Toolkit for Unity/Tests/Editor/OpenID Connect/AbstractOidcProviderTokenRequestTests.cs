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
        public IEnumerator RequestTokensAsync_Success_ReturnsCompleteAnswer()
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

            Task<TokenRequestResult> task = provider.RequestTokensAsync("myCode", "http://127.0.0.1/");

            yield return AsyncTest.WaitForTask(task);

            Assert.IsTrue(task.Result.Success);
            Assert.AreEqual(TokenRequestErrorKind.None, task.Result.ErrorKind);
            Assert.AreSame(answer, task.Result.Answer);
            Assert.AreEqual("myRefreshToken", task.Result.Answer.refresh_token);
            Assert.AreEqual("myIdToken", task.Result.Answer.id_token);
            Assert.AreEqual(3600, task.Result.Answer.expires_in);
        }

        [UnityTest]
        public IEnumerator RequestTokensAsync_SendsGrantTypeCodeRedirectUriAndClientCredentialsInBody()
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

            Task<TokenRequestResult> task = provider.RequestTokensAsync("myCode", "http://127.0.0.1:1234/");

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
        public IEnumerator RequestTokensAsync_NoClientData_ReturnsMissingClientData()
        {
            LearningLayersOidcProvider provider = CreateProvider();

            LogAssert.Expect(LogType.Error,
                new Regex(@"\w*No client data supplied for the OpenID Connect Client\w*"));

            Task<TokenRequestResult> task = provider.RequestTokensAsync("", "");

            yield return AsyncTest.WaitForTask(task);

            Assert.IsFalse(task.Result.Success);
            Assert.IsNull(task.Result.Answer);
            Assert.AreEqual(TokenRequestErrorKind.MissingClientData, task.Result.ErrorKind);
        }

        [UnityTest]
        public IEnumerator RequestTokensAsync_WebResponseFailedWithCode_ReturnsHttpError()
        {
            LearningLayersOidcProvider provider = CreateProvider();
            provider.ClientData = new ClientData("myClientId", "myClientSecret");
            ReturnsWebResponse(provider, new WebResponse<string>("my error", 400));

            LogAssert.Expect(LogType.Error, new Regex(@"\w*my error\w*"));

            Task<TokenRequestResult> task = provider.RequestTokensAsync("", "");

            yield return AsyncTest.WaitForTask(task);

            Assert.IsFalse(task.Result.Success);
            Assert.IsNull(task.Result.Answer);
            Assert.AreEqual(TokenRequestErrorKind.HttpError, task.Result.ErrorKind);
            Assert.AreEqual(400, task.Result.StatusCode);
            StringAssert.Contains("my error", task.Result.Message);
        }

        [UnityTest]
        public IEnumerator RequestTokensAsync_AnswerContainsError_ReturnsProviderErrorAndLogsError()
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

            Task<TokenRequestResult> task = provider.RequestTokensAsync("", "");

            yield return AsyncTest.WaitForTask(task);

            Assert.IsFalse(task.Result.Success);
            Assert.IsNull(task.Result.Answer);
            Assert.AreEqual(TokenRequestErrorKind.ProviderError, task.Result.ErrorKind);
            Assert.AreEqual(200, task.Result.StatusCode);
            Assert.AreEqual("bad_verification_code", task.Result.Error);
            Assert.AreEqual("The code passed is incorrect or expired.", task.Result.ErrorDescription);
        }

        [UnityTest]
        public IEnumerator RequestTokensAsync_AnswerWithoutAccessToken_ReturnsMissingAccessToken()
        {
            LearningLayersOidcProvider provider = CreateProvider();
            provider.ClientData = new ClientData("myClientId", "myClientSecret");
            ReturnsWebResponse(provider, new WebResponse<string>("json string", null, 200));
            A.CallTo(() => provider.JsonSerializer.FromJson<AbstractAuthorizationFlowAnswer>(A<string>.Ignored))
                .Returns(new AbstractAuthorizationFlowAnswer() { access_token = "" });

            LogAssert.Expect(LogType.Error, new Regex(@"\w*did not contain an access token\w*"));

            Task<TokenRequestResult> task = provider.RequestTokensAsync("", "");

            yield return AsyncTest.WaitForTask(task);

            Assert.IsFalse(task.Result.Success);
            Assert.IsNull(task.Result.Answer);
            Assert.AreEqual(TokenRequestErrorKind.MissingAccessToken, task.Result.ErrorKind);
        }

        [UnityTest]
        public IEnumerator RequestTokensAsync_ParseReturnsNull_ReturnsInvalidResponse()
        {
            LearningLayersOidcProvider provider = CreateProvider();
            provider.ClientData = new ClientData("myClientId", "myClientSecret");
            ReturnsWebResponse(provider, new WebResponse<string>("json string", null, 200));
            A.CallTo(() => provider.JsonSerializer.FromJson<AbstractAuthorizationFlowAnswer>(A<string>.Ignored))
                .Returns(null);

            LogAssert.Expect(LogType.Error, new Regex(@"\w*Could not parse the token response\w*"));

            Task<TokenRequestResult> task = provider.RequestTokensAsync("", "");

            yield return AsyncTest.WaitForTask(task);

            Assert.IsFalse(task.Result.Success);
            Assert.IsNull(task.Result.Answer);
            Assert.AreEqual(TokenRequestErrorKind.InvalidResponse, task.Result.ErrorKind);
        }

        [UnityTest]
        public IEnumerator RequestTokensAsync_TokenEndpointMissing_InitializesEndpoints()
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

            Task<TokenRequestResult> task = provider.RequestTokensAsync("myCode", "http://127.0.0.1/");

            yield return AsyncTest.WaitForTask(task);

            Assert.AreEqual("https://www.myprovider.com/discovered/token", requestUri);
            Assert.IsTrue(task.Result.Success);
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

        [UnityTest]
        public IEnumerator RequestTokensAsync_NoResponseCode_ReturnsNetworkError()
        {
            LearningLayersOidcProvider provider = CreateProvider();
            provider.ClientData = new ClientData("myClientId", "myClientSecret");
            ReturnsWebResponse(provider, new WebResponse<string>("Cannot connect to destination host", 0));

            LogAssert.Expect(LogType.Error, new Regex(@"Cannot connect to destination host"));

            Task<TokenRequestResult> task = provider.RequestTokensAsync("myCode", "http://127.0.0.1/");

            yield return AsyncTest.WaitForTask(task);

            Assert.IsFalse(task.Result.Success);
            Assert.AreEqual(TokenRequestErrorKind.NetworkError, task.Result.ErrorKind);
            Assert.AreEqual(0, task.Result.StatusCode);
            Assert.AreEqual("Cannot connect to destination host", task.Result.Message);
        }

        [UnityTest]
        public IEnumerator RequestTokensAsync_ServerErrorWithHtmlBody_ReturnsHttpError()
        {
            LearningLayersOidcProvider provider = CreateProvider();
            provider.ClientData = new ClientData("myClientId", "myClientSecret");
            ReturnsWebResponse(provider, new WebResponse<string>(false, "<html>Internal error</html>", null, 500, "HTTP/1.1 500 Internal Server Error"));
            A.CallTo(() => provider.JsonSerializer.FromJson<AbstractAuthorizationFlowAnswer>(A<string>.Ignored))
                .Throws(new System.ArgumentException("Invalid JSON"));

            LogAssert.Expect(LogType.Error, new Regex(@"500 Internal Server Error"));

            Task<TokenRequestResult> task = provider.RequestTokensAsync("myCode", "http://127.0.0.1/");

            yield return AsyncTest.WaitForTask(task);

            Assert.IsFalse(task.Result.Success);
            Assert.AreEqual(TokenRequestErrorKind.HttpError, task.Result.ErrorKind);
            Assert.AreEqual(500, task.Result.StatusCode);
            Assert.IsNull(task.Result.Error);
        }

        [UnityTest]
        public IEnumerator RequestTokensAsync_HttpErrorWithOAuthErrorBody_ReturnsProviderError()
        {
            LearningLayersOidcProvider provider = CreateProvider();
            provider.ClientData = new ClientData("myClientId", "myClientSecret");
            ReturnsWebResponse(provider, new WebResponse<string>(false,
                "{\"error\":\"invalid_grant\",\"error_description\":\"Code not valid\"}", null, 400, "HTTP/1.1 400 Bad Request"));
            A.CallTo(() => provider.JsonSerializer.FromJson<AbstractAuthorizationFlowAnswer>(A<string>.Ignored))
                .Returns(new AbstractAuthorizationFlowAnswer() { error = "invalid_grant", error_description = "Code not valid" });

            LogAssert.Expect(LogType.Error, new Regex(@"400 Bad Request"));

            Task<TokenRequestResult> task = provider.RequestTokensAsync("myCode", "http://127.0.0.1/");

            yield return AsyncTest.WaitForTask(task);

            Assert.IsFalse(task.Result.Success);
            Assert.AreEqual(TokenRequestErrorKind.ProviderError, task.Result.ErrorKind);
            Assert.AreEqual(400, task.Result.StatusCode);
            Assert.AreEqual("invalid_grant", task.Result.Error);
            Assert.AreEqual("Code not valid", task.Result.ErrorDescription);
        }

        [UnityTest]
        public IEnumerator RequestTokensAsync_SuccessResponseNotJson_ReturnsInvalidResponse()
        {
            LearningLayersOidcProvider provider = CreateProvider();
            provider.ClientData = new ClientData("myClientId", "myClientSecret");
            ReturnsWebResponse(provider, new WebResponse<string>("not json", null, 200));
            A.CallTo(() => provider.JsonSerializer.FromJson<AbstractAuthorizationFlowAnswer>(A<string>.Ignored))
                .Throws(new System.ArgumentException("Invalid JSON"));

            LogAssert.Expect(LogType.Error, new Regex(@"Could not parse the token response"));

            Task<TokenRequestResult> task = provider.RequestTokensAsync("myCode", "http://127.0.0.1/");

            yield return AsyncTest.WaitForTask(task);

            Assert.IsFalse(task.Result.Success);
            Assert.AreEqual(TokenRequestErrorKind.InvalidResponse, task.Result.ErrorKind);
        }

        [UnityTest]
        public IEnumerator GetAccessTokenFromCodeAsync_RequestFailed_ReturnsEmptyString()
        {
            LearningLayersOidcProvider provider = CreateProvider();
            provider.ClientData = new ClientData("myClientId", "myClientSecret");
            ReturnsWebResponse(provider, new WebResponse<string>("Cannot connect", 0));

            LogAssert.Expect(LogType.Error, new Regex(@"Cannot connect"));

#pragma warning disable CS0618
            Task<string> task = provider.GetAccessTokenFromCodeAsync("myCode", "http://127.0.0.1/");
#pragma warning restore CS0618

            yield return AsyncTest.WaitForTask(task);

            Assert.AreEqual("", task.Result);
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
