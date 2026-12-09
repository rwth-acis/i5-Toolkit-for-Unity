using FakeItEasy;
using i5.Toolkit.Core.Editor.TestHelpers;
using i5.Toolkit.Core.OpenIDConnectClient;
using i5.Toolkit.Core.TestHelpers;
using NUnit.Framework;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.TestTools;

namespace i5.Toolkit.Core.Tests.OpenIDConnectClient
{
    public class OpenIDConnectServiceTests
    {
        /// <summary>
        /// Resets the scene to the standard test scene before executed each test
        /// </summary>
        [SetUp]
        public void ResetScene()
        {
            EditModeTestUtilities.ResetScene();
        }

        [Test]
        public void ServerListener_DefaultNotNull()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            Assert.NotNull(oidc.ServerListener);
        }

        [Test]
        public void Cleanup_ServerRunning_StopsServer()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IRedirectServerListener serverListener = A.Fake<IRedirectServerListener>();
            A.CallTo(() => serverListener.ServerActive).Returns(true);
            oidc.ServerListener = serverListener;

            oidc.Cleanup();

            A.CallTo(() => serverListener.StopServerImmediately()).MustHaveHappened();
        }

        [Test]
        public void Cleanup_ServerNotRunning_ServerNotStopped()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IRedirectServerListener serverListener = A.Fake<IRedirectServerListener>();
            A.CallTo(() => serverListener.ServerActive).Returns(false);
            oidc.ServerListener = serverListener;

            oidc.Cleanup();

            A.CallTo(() => serverListener.StopServerImmediately()).MustNotHaveHappened();
        }

        [Test]
        public void Cleanup_LoggedOut_DoesNotRaiseLogoutEvent()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.ServerListener = A.Fake<IRedirectServerListener>();

            int eventCalls = 0;
            oidc.LogoutCompleted += delegate
            {
                eventCalls++;
            };

            oidc.Cleanup();

            Assert.AreEqual(0, eventCalls);
        }

        [Test]
        public void Cleanup_LoggedIn_RaisesLogoutEvent()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.ServerListener = A.Fake<IRedirectServerListener>();
            oidc.LoginWithAccessToken("abcd");

            int eventCalls = 0;
            oidc.LogoutCompleted += delegate
            {
                eventCalls++;
            };

            oidc.Cleanup();

            Assert.AreEqual(1, eventCalls);
        }

        [UnityTest]
        public IEnumerator OpenLoginPageAsync_OpensLoginPageWithHttpRedirect()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider provider = CreateProviderFake();
            oidc.OidcProvider = provider;
            IRedirectServerListener server = A.Fake<IRedirectServerListener>();
            A.CallTo(() => server.GenerateListeningUri(A<string>.Ignored))
                .ReturnsLazily((string schema) => schema + "://127.0.0.1:1234");
            server.ListeningUri = "http://127.0.0.1:1234";
            oidc.ServerListener = server;

            Task task = oidc.OpenLoginPageAsync();

            yield return AsyncTest.WaitForTask(task);

            A.CallTo(() => provider.OpenLoginPage(A<string[]>.Ignored, A<string>.That.IsEqualTo("http://127.0.0.1:1234")))
                .MustHaveHappened();
        }

        [UnityTest]
        public IEnumerator OpenLoginPageAsync_NoRedirectUriGiven_UsesDefaultPage()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider provider = CreateProviderFake();
            oidc.OidcProvider = provider;
            IRedirectServerListener server = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = server;

            Task task = oidc.OpenLoginPageAsync();

            yield return AsyncTest.WaitForTask(task);

            Assert.IsFalse(server.ResponseString.Contains("<meta http-equiv=\"Refresh\""));
        }

        [UnityTest]
        public IEnumerator OpenLoginpageAsync_RedirectUriGiven_RedirectUriInResponseString()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider provider = CreateProviderFake();
            oidc.OidcProvider = provider;
            oidc.RedirectURI = "http://test.com";
            IRedirectServerListener server = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = server;

            Task task = oidc.OpenLoginPageAsync();

            yield return AsyncTest.WaitForTask(task);

            Debug.Log("Resp: " + server.ResponseString);
            Assert.IsTrue(server.ResponseString.Contains("<meta http-equiv=\"Refresh\" content=\"0; url = http://test.com\" />"));
        }

        [UnityTest]
        public IEnumerator OpenLoginPageAsync_Called_ServerStarted()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider provider = CreateProviderFake();
            oidc.OidcProvider = provider;
            IRedirectServerListener server = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = server;

            Task task = oidc.OpenLoginPageAsync();

            yield return AsyncTest.WaitForTask(task);

            A.CallTo(() => server.StartServer()).MustHaveHappened();
        }

        [UnityTest]
        public IEnumerator OpenLoginPageAsync_OidcProviderNull_LoginFailedConfigurationError()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.OidcProvider = null;
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            LogAssert.Expect(LogType.Error, new Regex(@"\w*OIDC provider is not set\w*"));

            Task task = oidc.OpenLoginPageAsync();

            yield return AsyncTest.WaitForTask(task);

            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(LoginFailureReason.ConfigurationError, failures[0].Reason);
        }

        [UnityTest]
        public IEnumerator OpenLoginPageAsync_ServerListenerNull_LoginFailedConfigurationError()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.OidcProvider = CreateProviderFake();
            oidc.ServerListener = null;
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            LogAssert.Expect(LogType.Error, new Regex(@"\w*Redirect server listener is not set\w*"));

            Task task = oidc.OpenLoginPageAsync();

            yield return AsyncTest.WaitForTask(task);

            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(LoginFailureReason.ConfigurationError, failures[0].Reason);
        }

        [UnityTest]
        public IEnumerator OpenLoginPageAsync_EndpointsEmpty_LoginFailedAndServerNotStarted()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider provider = A.Fake<IOidcProvider>();
            A.CallTo(() => provider.InitializeEndpointsAsync())
                .Returns(Task.FromResult(new EndpointsData("", "", "")));
            oidc.OidcProvider = provider;
            IRedirectServerListener server = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = server;
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            LogAssert.Expect(LogType.Error, new Regex(@"endpoints of the OpenID Connect provider could not be fetched"));

            Task task = oidc.OpenLoginPageAsync();

            yield return AsyncTest.WaitForTask(task);

            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(LoginFailureReason.EndpointsUnavailable, failures[0].Reason);
            A.CallTo(() => server.StartServer()).MustNotHaveHappened();
            A.CallTo(() => provider.OpenLoginPage(A<string[]>.Ignored, A<string>.Ignored)).MustNotHaveHappened();
        }

        [UnityTest]
        public IEnumerator OpenLoginPageAsync_EndpointsNull_LoginFailedEndpointsUnavailable()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider provider = A.Fake<IOidcProvider>();
            A.CallTo(() => provider.InitializeEndpointsAsync()).Returns(Task.FromResult<EndpointsData>(null));
            oidc.OidcProvider = provider;
            oidc.ServerListener = A.Fake<IRedirectServerListener>();
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            LogAssert.Expect(LogType.Error, new Regex(@"endpoints of the OpenID Connect provider could not be fetched"));

            Task task = oidc.OpenLoginPageAsync();

            yield return AsyncTest.WaitForTask(task);

            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(LoginFailureReason.EndpointsUnavailable, failures[0].Reason);
        }

        [UnityTest]
        public IEnumerator OpenLoginPageAsync_EndpointsThrow_LoginFailedWithException()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider provider = A.Fake<IOidcProvider>();
            InvalidOperationException exception = new InvalidOperationException("simulated discovery error");
            A.CallTo(() => provider.InitializeEndpointsAsync()).Throws(exception);
            oidc.OidcProvider = provider;
            IRedirectServerListener server = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = server;
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            LogAssert.Expect(LogType.Error, new Regex(@"simulated discovery error"));

            Task task = oidc.OpenLoginPageAsync();

            yield return AsyncTest.WaitForTask(task);

            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(LoginFailureReason.EndpointsUnavailable, failures[0].Reason);
            Assert.AreSame(exception, failures[0].Exception);
            A.CallTo(() => server.StartServer()).MustNotHaveHappened();
        }

        [UnityTest]
        public IEnumerator OpenLoginPageAsync_StartServerThrows_LoginFailedRedirectServerFailed()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider provider = CreateProviderFake();
            oidc.OidcProvider = provider;
            IRedirectServerListener server = A.Fake<IRedirectServerListener>();
            InvalidOperationException exception = new InvalidOperationException("port in use");
            A.CallTo(() => server.StartServer()).Throws(exception);
            oidc.ServerListener = server;
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            LogAssert.Expect(LogType.Error, new Regex(@"port in use"));

            Task task = oidc.OpenLoginPageAsync();

            yield return AsyncTest.WaitForTask(task);

            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(LoginFailureReason.RedirectServerFailed, failures[0].Reason);
            Assert.AreSame(exception, failures[0].Exception);
            A.CallTo(() => provider.OpenLoginPage(A<string[]>.Ignored, A<string>.Ignored)).MustNotHaveHappened();

            // the handler was unsubscribed again: a redirect that arrives now is not processed
            server.RedirectReceived += Raise.With(A.Fake<RedirectReceivedEventArgs>());
            oidc.Update();
            A.CallTo(() => provider.GetAuthorizationCode(A<Dictionary<string, string>>.Ignored)).MustNotHaveHappened();
        }

        [UnityTest]
        public IEnumerator OpenLoginPageAsync_OpenLoginPageThrows_LoginFailedAndServerStopped()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider provider = CreateProviderFake();
            InvalidOperationException exception = new InvalidOperationException("browser failed");
            A.CallTo(() => provider.OpenLoginPage(A<string[]>.Ignored, A<string>.Ignored)).Throws(exception);
            oidc.OidcProvider = provider;
            IRedirectServerListener server = A.Fake<IRedirectServerListener>();
            bool serverActive = false;
            A.CallTo(() => server.ServerActive).ReturnsLazily(() => serverActive);
            A.CallTo(() => server.StartServer()).Invokes(() => serverActive = true);
            oidc.ServerListener = server;
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            LogAssert.Expect(LogType.Error, new Regex(@"browser failed"));

            Task task = oidc.OpenLoginPageAsync();

            yield return AsyncTest.WaitForTask(task);

            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(LoginFailureReason.UnexpectedException, failures[0].Reason);
            Assert.AreSame(exception, failures[0].Exception);
            A.CallTo(() => server.StopServerImmediately()).MustHaveHappenedOnceExactly();
        }

        [UnityTest]
        public IEnumerator OnRedirect_AuthFlow_ExtractsCode()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider oidcProvider = CreateProviderFake();
            A.CallTo(() => oidcProvider.AuthorizationFlow).Returns(AuthorizationFlow.AUTHORIZATION_CODE);
            A.CallTo(() => oidcProvider.GetAuthorizationCode(A<Dictionary<string, string>>.Ignored)).Returns("myCode");
            A.CallTo(() => oidcProvider.RequestTokensAsync(A<string>.Ignored, A<string>.Ignored))
                .Returns(Task.FromResult(TokenRequestResult.Succeeded(new AbstractAuthorizationFlowAnswer() { access_token = "myAccessToken" })));
            oidc.OidcProvider = oidcProvider;
            IRedirectServerListener serverListener = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = serverListener;

            Task task = oidc.OpenLoginPageAsync();

            yield return AsyncTest.WaitForTask(task);

            RedirectReceivedEventArgs redirectReceivedEventArgs = A.Fake<RedirectReceivedEventArgs>();
            serverListener.RedirectReceived += Raise.With(redirectReceivedEventArgs);

            oidc.Update();

            A.CallTo(() => oidcProvider.GetAuthorizationCode(A<Dictionary<string, string>>.Ignored)).MustHaveHappenedOnceExactly();
        }

        [UnityTest]
        public IEnumerator OnRedirect_AuthFlow_RetrievesAccessToken()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider oidcProvider = CreateProviderFake();
            A.CallTo(() => oidcProvider.GetAuthorizationCode(A<Dictionary<string, string>>.Ignored)).Returns("myCode");
            A.CallTo(() => oidcProvider.RequestTokensAsync(A<string>.Ignored, A<string>.Ignored))
                .Returns(Task.FromResult(TokenRequestResult.Succeeded(new AbstractAuthorizationFlowAnswer() { access_token = "myAccessToken" })));
            A.CallTo(() => oidcProvider.AuthorizationFlow).Returns(AuthorizationFlow.AUTHORIZATION_CODE);
            oidc.OidcProvider = oidcProvider;
            IRedirectServerListener serverListener = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = serverListener;

            Task task = oidc.OpenLoginPageAsync();

            yield return AsyncTest.WaitForTask(task);

            RedirectReceivedEventArgs redirectReceivedEventArgs = A.Fake<RedirectReceivedEventArgs>();
            serverListener.RedirectReceived += Raise.With(redirectReceivedEventArgs);

            oidc.Update();

            A.CallTo(() => oidcProvider.RequestTokensAsync("myCode", A<string>.Ignored)).MustHaveHappenedOnceExactly();
            Assert.AreEqual("myAccessToken", oidc.AccessToken);
        }

        [UnityTest]
        public IEnumerator OnRedirect_ImplicitFlow_AccessTokenRetrieved()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider oidcProvider = CreateProviderFake();
            A.CallTo(() => oidcProvider.GetAccessToken(A<Dictionary<string, string>>.Ignored)).Returns("myAccessToken");
            A.CallTo(() => oidcProvider.AuthorizationFlow).Returns(AuthorizationFlow.IMPLICIT);
            oidc.OidcProvider = oidcProvider;
            IRedirectServerListener serverListener = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = serverListener;

            Task task = oidc.OpenLoginPageAsync();

            yield return AsyncTest.WaitForTask(task);

            RedirectReceivedEventArgs redirectReceivedEventArgs = A.Fake<RedirectReceivedEventArgs>();
            serverListener.RedirectReceived += Raise.With(redirectReceivedEventArgs);

            oidc.Update();

            Assert.AreEqual("myAccessToken", oidc.AccessToken);
        }

        [UnityTest]
        public IEnumerator OnRedirect_RedirectContainsError_ErrorLogged()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider oidcProvider = CreateProviderFake();
            string errorMsg;
            A.CallTo(() => oidcProvider.ParametersContainError(A<Dictionary<string, string>>.Ignored, out errorMsg))
                .Returns(true)
                .AssignsOutAndRefParameters("This is a simulated fail");
            oidc.OidcProvider = oidcProvider;
            IRedirectServerListener serverListener = A.Fake<IRedirectServerListener>();
            RedirectReceivedEventArgs redirectReceivedEventArgs = A.Fake<RedirectReceivedEventArgs>();
            oidc.ServerListener = serverListener;

            LogAssert.Expect(LogType.Error, new Regex(@"\w*This is a simulated fail\w*"));

            Task task = oidc.OpenLoginPageAsync();
            yield return AsyncTest.WaitForTask(task);

            serverListener.RedirectReceived += Raise.With(redirectReceivedEventArgs);

            oidc.Update();

            A.CallTo(() => oidcProvider.ParametersContainError(A<Dictionary<string, string>>.Ignored, out errorMsg))
                .MustHaveHappenedOnceExactly();
            Assert.IsTrue(string.IsNullOrEmpty(oidc.AccessToken));
            A.CallTo(() => oidcProvider.RequestTokensAsync(A<string>.Ignored, A<string>.Ignored)).MustNotHaveHappened();
        }

        [UnityTest]
        public IEnumerator OnRedirect_Success_EventRaised()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider oidcProvider = CreateProviderFake();
            A.CallTo(() => oidcProvider.GetAuthorizationCode(A<Dictionary<string, string>>.Ignored)).Returns("myCode");
            A.CallTo(() => oidcProvider.RequestTokensAsync(A<string>.Ignored, A<string>.Ignored))
                .Returns(Task.FromResult(TokenRequestResult.Succeeded(new AbstractAuthorizationFlowAnswer() { access_token = "myAccessToken" })));
            oidc.OidcProvider = oidcProvider;
            IRedirectServerListener serverListener = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = serverListener;
            RedirectReceivedEventArgs redirectReceivedEventArgs = A.Fake<RedirectReceivedEventArgs>();

            int eventCalls = 0;

            oidc.LoginCompleted += delegate
            {
                eventCalls++;
            };
            Task task = oidc.OpenLoginPageAsync();
            yield return AsyncTest.WaitForTask(task);

            serverListener.RedirectReceived += Raise.With(redirectReceivedEventArgs);
            oidc.Update();

            Assert.AreEqual(1, eventCalls);
        }

        [UnityTest]
        public IEnumerator OnRedirect_AuthFlowSuccess_TokensContainAllValues()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider oidcProvider = CreateCodeFlowProvider(new AbstractAuthorizationFlowAnswer()
            {
                access_token = "myAccessToken",
                token_type = "Bearer",
                id_token = "myIdToken",
                refresh_token = "myRefreshToken",
                scope = "openid profile",
                expires_in = 3600
            });
            oidc.OidcProvider = oidcProvider;
            IRedirectServerListener serverListener = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = serverListener;

            DateTime before = DateTime.UtcNow;
            yield return ReceiveRedirect(oidc, serverListener);
            DateTime after = DateTime.UtcNow;

            Assert.IsNotNull(oidc.Tokens);
            Assert.AreEqual("myAccessToken", oidc.Tokens.AccessToken);
            Assert.AreEqual("Bearer", oidc.Tokens.TokenType);
            Assert.AreEqual("myIdToken", oidc.Tokens.IdToken);
            Assert.AreEqual("myRefreshToken", oidc.Tokens.RefreshToken);
            CollectionAssert.AreEqual(new[] { "openid", "profile" }, oidc.Tokens.Scopes);
            Assert.IsTrue(oidc.Tokens.ExpiresAt.HasValue);
            Assert.GreaterOrEqual(oidc.Tokens.ExpiresAt.Value, before.AddSeconds(3600));
            Assert.LessOrEqual(oidc.Tokens.ExpiresAt.Value, after.AddSeconds(3600));
        }

        [UnityTest]
        public IEnumerator OnRedirect_AuthFlowSuccess_EventArgsContainTokens()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.OidcProvider = CreateCodeFlowProvider(new AbstractAuthorizationFlowAnswer() { access_token = "myAccessToken" });
            IRedirectServerListener serverListener = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = serverListener;
            LoginCompletedEventArgs receivedArgs = null;
            oidc.LoginCompleted += (sender, args) => receivedArgs = args;

            yield return ReceiveRedirect(oidc, serverListener);

            Assert.IsNotNull(receivedArgs);
            Assert.IsNotNull(oidc.Tokens);
            Assert.AreSame(oidc.Tokens, receivedArgs.Tokens);
        }

        [UnityTest]
        public IEnumerator OnRedirect_TokenRequestFailed_LoginFailedWithResult()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider oidcProvider = CreateCodeFlowProvider(null);
            TokenRequestResult failedResult = TokenRequestResult.Failed(TokenRequestErrorKind.ProviderError,
                "invalid_grant", 400, "invalid_grant", "Code not valid");
            A.CallTo(() => oidcProvider.RequestTokensAsync(A<string>.Ignored, A<string>.Ignored))
                .Returns(Task.FromResult(failedResult));
            oidc.OidcProvider = oidcProvider;
            IRedirectServerListener serverListener = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = serverListener;
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);
            int completedCalls = 0;
            oidc.LoginCompleted += delegate { completedCalls++; };

            LogAssert.Expect(LogType.Error, new Regex(@"The token request failed: invalid_grant"));

            yield return ReceiveRedirect(oidc, serverListener);

            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(LoginFailureReason.TokenRequestFailed, failures[0].Reason);
            Assert.AreSame(failedResult, failures[0].TokenRequest);
            Assert.IsNull(oidc.Tokens);
            Assert.IsFalse(oidc.IsLoggedIn);
            Assert.AreEqual(0, completedCalls);
        }

        [UnityTest]
        public IEnumerator OnRedirect_TokenRequestReturnsNull_LoginFailedTokenRequestFailed()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider oidcProvider = CreateCodeFlowProvider(null);
            A.CallTo(() => oidcProvider.RequestTokensAsync(A<string>.Ignored, A<string>.Ignored))
                .Returns(Task.FromResult<TokenRequestResult>(null));
            oidc.OidcProvider = oidcProvider;
            IRedirectServerListener serverListener = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = serverListener;
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            LogAssert.Expect(LogType.Error, new Regex(@"The token request failed"));

            yield return ReceiveRedirect(oidc, serverListener);

            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(LoginFailureReason.TokenRequestFailed, failures[0].Reason);
            Assert.IsNull(failures[0].TokenRequest);
            Assert.IsFalse(oidc.IsLoggedIn);
        }

        [UnityTest]
        public IEnumerator OnRedirect_TokenRequestThrows_LoginFailedWithException()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider oidcProvider = CreateCodeFlowProvider(null);
            InvalidOperationException exception = new InvalidOperationException("simulated exception");
            A.CallTo(() => oidcProvider.RequestTokensAsync(A<string>.Ignored, A<string>.Ignored)).Throws(exception);
            oidc.OidcProvider = oidcProvider;
            IRedirectServerListener serverListener = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = serverListener;
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            LogAssert.Expect(LogType.Error, new Regex(@"simulated exception"));

            yield return ReceiveRedirect(oidc, serverListener);

            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(LoginFailureReason.UnexpectedException, failures[0].Reason);
            Assert.AreSame(exception, failures[0].Exception);
            Assert.IsFalse(oidc.IsLoggedIn);
        }

        [UnityTest]
        public IEnumerator OnRedirect_RedirectContainsError_LoginFailedWithProviderError()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider oidcProvider = CreateProviderFake();
            string errorMsg;
            A.CallTo(() => oidcProvider.ParametersContainError(A<Dictionary<string, string>>.Ignored, out errorMsg))
                .Returns(true)
                .AssignsOutAndRefParameters("access_denied");
            oidc.OidcProvider = oidcProvider;
            IRedirectServerListener serverListener = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = serverListener;
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);
            RedirectReceivedEventArgs redirect = new RedirectReceivedEventArgs(
                new Dictionary<string, string>() { { "error", "access_denied" }, { "error_description", "The user denied access" } },
                "http://127.0.0.1:1234/");

            LogAssert.Expect(LogType.Error, new Regex(@"access_denied"));

            yield return ReceiveRedirect(oidc, serverListener, redirect);

            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(LoginFailureReason.ProviderError, failures[0].Reason);
            Assert.AreEqual("access_denied", failures[0].ProviderError);
            Assert.AreEqual("The user denied access", failures[0].ProviderErrorDescription);
            A.CallTo(() => oidcProvider.RequestTokensAsync(A<string>.Ignored, A<string>.Ignored)).MustNotHaveHappened();
        }

        [UnityTest]
        public IEnumerator OnRedirect_NoCode_LoginFailedWithMissingCode_NoTokenRequest()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider oidcProvider = CreateProviderFake();
            A.CallTo(() => oidcProvider.AuthorizationFlow).Returns(AuthorizationFlow.AUTHORIZATION_CODE);
            A.CallTo(() => oidcProvider.GetAuthorizationCode(A<Dictionary<string, string>>.Ignored)).Returns("");
            oidc.OidcProvider = oidcProvider;
            IRedirectServerListener serverListener = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = serverListener;
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            LogAssert.Expect(LogType.Error, new Regex(@"did not contain an authorization code"));

            yield return ReceiveRedirect(oidc, serverListener);

            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(LoginFailureReason.MissingAuthorizationCode, failures[0].Reason);
            A.CallTo(() => oidcProvider.RequestTokensAsync(A<string>.Ignored, A<string>.Ignored)).MustNotHaveHappened();
        }

        [UnityTest]
        public IEnumerator OnRedirect_ImplicitFlowNoToken_LoginFailedWithMissingCode()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider oidcProvider = CreateProviderFake();
            A.CallTo(() => oidcProvider.AuthorizationFlow).Returns(AuthorizationFlow.IMPLICIT);
            A.CallTo(() => oidcProvider.GetAccessToken(A<Dictionary<string, string>>.Ignored)).Returns("");
            oidc.OidcProvider = oidcProvider;
            IRedirectServerListener serverListener = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = serverListener;
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            LogAssert.Expect(LogType.Error, new Regex(@"did not contain an access token"));

            yield return ReceiveRedirect(oidc, serverListener);

            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(LoginFailureReason.MissingAuthorizationCode, failures[0].Reason);
            Assert.IsFalse(oidc.IsLoggedIn);
        }

        [UnityTest]
        public IEnumerator OnRedirect_ProviderNull_LoginFailedConfigurationError()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.OidcProvider = CreateCodeFlowProvider(new AbstractAuthorizationFlowAnswer() { access_token = "myAccessToken" });
            IRedirectServerListener serverListener = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = serverListener;
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            Task task = oidc.OpenLoginPageAsync();
            yield return AsyncTest.WaitForTask(task);
            // the provider is removed while the login page is open
            oidc.OidcProvider = null;

            LogAssert.Expect(LogType.Error, new Regex(@"OIDC provider is not set"));

            serverListener.RedirectReceived += Raise.With(A.Fake<RedirectReceivedEventArgs>());
            oidc.Update();

            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(LoginFailureReason.ConfigurationError, failures[0].Reason);
        }

        [UnityTest]
        public IEnumerator OnRedirect_Success_LoginFailedNotRaised()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.OidcProvider = CreateCodeFlowProvider(new AbstractAuthorizationFlowAnswer() { access_token = "myAccessToken" });
            IRedirectServerListener serverListener = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = serverListener;
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            yield return ReceiveRedirect(oidc, serverListener);

            Assert.AreEqual(0, failures.Count);
            Assert.IsTrue(oidc.IsLoggedIn);
        }

        [UnityTest]
        public IEnumerator OnRedirect_SubscribedThroughInterface_LoginCompletedRaised()
        {
            OpenIDConnectService service = new OpenIDConnectService();
            service.OidcProvider = CreateCodeFlowProvider(new AbstractAuthorizationFlowAnswer() { access_token = "myAccessToken" });
            IRedirectServerListener serverListener = A.Fake<IRedirectServerListener>();
            service.ServerListener = serverListener;
            // both events must be available on the interface
            IOpenIDConnectService oidc = service;
            int completedCalls = 0;
            int failedCalls = 0;
            oidc.LoginCompleted += delegate { completedCalls++; };
            oidc.LoginFailed += delegate { failedCalls++; };

            yield return ReceiveRedirect(service, serverListener);

            Assert.AreEqual(1, completedCalls);
            Assert.AreEqual(0, failedCalls);
        }

        [UnityTest]
        public IEnumerator OnRedirect_FailedThenSuccessful_SecondAttemptLogsIn()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider oidcProvider = CreateCodeFlowProvider(null);
            A.CallTo(() => oidcProvider.RequestTokensAsync(A<string>.Ignored, A<string>.Ignored))
                .ReturnsNextFromSequence(
                    Task.FromResult(TokenRequestResult.Failed(TokenRequestErrorKind.NetworkError, "offline")),
                    Task.FromResult(TokenRequestResult.Succeeded(new AbstractAuthorizationFlowAnswer() { access_token = "myAccessToken" })));
            oidc.OidcProvider = oidcProvider;
            IRedirectServerListener serverListener = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = serverListener;
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);
            int completedCalls = 0;
            oidc.LoginCompleted += delegate { completedCalls++; };

            LogAssert.Expect(LogType.Error, new Regex(@"The token request failed: offline"));

            yield return ReceiveRedirect(oidc, serverListener);
            Assert.AreEqual(1, failures.Count);
            Assert.IsFalse(oidc.IsLoggedIn);

            // update without a new redirect must not process the old redirect again
            oidc.Update();
            Assert.AreEqual(1, failures.Count);
            A.CallTo(() => oidcProvider.RequestTokensAsync(A<string>.Ignored, A<string>.Ignored)).MustHaveHappenedOnceExactly();

            yield return ReceiveRedirect(oidc, serverListener);

            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(1, completedCalls);
            Assert.IsTrue(oidc.IsLoggedIn);
        }

        [UnityTest]
        public IEnumerator OnRedirect_FailureWhileLoggedIn_TokensUnchanged()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider oidcProvider = CreateCodeFlowProvider(null);
            oidc.OidcProvider = oidcProvider;
            IRedirectServerListener serverListener = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = serverListener;
            oidc.LoginWithAccessToken("existingToken");
            OidcTokens tokensBefore = oidc.Tokens;

            LogAssert.Expect(LogType.Error, new Regex(@"The token request failed"));

            yield return ReceiveRedirect(oidc, serverListener);

            Assert.AreSame(tokensBefore, oidc.Tokens);
            Assert.AreEqual("existingToken", oidc.AccessToken);
        }

        [UnityTest]
        public IEnumerator OnRedirect_LoginCompletedSubscriberThrows_LoginFailedNotRaised()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.OidcProvider = CreateCodeFlowProvider(new AbstractAuthorizationFlowAnswer() { access_token = "myAccessToken" });
            IRedirectServerListener serverListener = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = serverListener;
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);
            oidc.LoginCompleted += delegate { throw new InvalidOperationException("subscriber failed"); };

            // the exception of the subscriber is rethrown by the async void method via the synchronization context
            // capture it there so that it does not leak into other tests
            Task task = oidc.OpenLoginPageAsync();
            yield return AsyncTest.WaitForTask(task);
            serverListener.RedirectReceived += Raise.With(A.Fake<RedirectReceivedEventArgs>());

            // the context must only be set around the call because the async void method captures the current context
            RecordingSynchronizationContext context = new RecordingSynchronizationContext();
            SynchronizationContext previousContext = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(context);
            try
            {
                oidc.Update();
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previousContext);
            }

            Assert.AreEqual(0, failures.Count);
            Assert.IsTrue(oidc.IsLoggedIn);
            Assert.AreEqual(1, context.PostedExceptions.Count);
            StringAssert.Contains("subscriber failed", context.PostedExceptions[0].Message);
        }

        private class RecordingSynchronizationContext : SynchronizationContext
        {
            public List<Exception> PostedExceptions { get; } = new List<Exception>();

            public override void Post(SendOrPostCallback d, object state)
            {
                // the posted callback rethrows the exception of the async void method
                try
                {
                    d(state);
                }
                catch (Exception e)
                {
                    PostedExceptions.Add(e);
                }
            }
        }

        [UnityTest]
        public IEnumerator OnRedirect_ProviderWithDefaultImplementation_LogsIn()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.OidcProvider = new TokenOnlyOidcProvider() { AccessTokenToReturn = "myAccessToken" };
            IRedirectServerListener serverListener = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = serverListener;

            yield return ReceiveRedirect(oidc, serverListener);

            Assert.IsTrue(oidc.IsLoggedIn);
            Assert.AreEqual("myAccessToken", oidc.Tokens.AccessToken);
            Assert.IsNull(oidc.Tokens.IdToken);
            Assert.IsNull(oidc.Tokens.RefreshToken);
            Assert.IsNull(oidc.Tokens.ExpiresAt);
        }

        [UnityTest]
        public IEnumerator OnRedirect_ImplicitFlow_TokensOnlyContainAccessToken()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider oidcProvider = CreateProviderFake();
            A.CallTo(() => oidcProvider.GetAccessToken(A<Dictionary<string, string>>.Ignored)).Returns("myAccessToken");
            A.CallTo(() => oidcProvider.AuthorizationFlow).Returns(AuthorizationFlow.IMPLICIT);
            oidc.OidcProvider = oidcProvider;
            IRedirectServerListener serverListener = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = serverListener;

            yield return ReceiveRedirect(oidc, serverListener);

            Assert.AreEqual("myAccessToken", oidc.Tokens.AccessToken);
            Assert.IsNull(oidc.Tokens.IdToken);
            Assert.IsNull(oidc.Tokens.RefreshToken);
            Assert.IsNull(oidc.Tokens.ExpiresAt);
        }

        /// <summary>
        /// Creates a provider fake whose endpoint discovery succeeds
        /// </summary>
        private IOidcProvider CreateProviderFake()
        {
            IOidcProvider provider = A.Fake<IOidcProvider>();
            A.CallTo(() => provider.InitializeEndpointsAsync())
                .Returns(Task.FromResult(new EndpointsData("https://auth", "https://token", "https://userinfo")));
            return provider;
        }

        private List<LoginFailedEventArgs> CollectFailures(OpenIDConnectService oidc)
        {
            List<LoginFailedEventArgs> failures = new List<LoginFailedEventArgs>();
            oidc.LoginFailed += (sender, args) => failures.Add(args);
            return failures;
        }

        private IOidcProvider CreateCodeFlowProvider(AbstractAuthorizationFlowAnswer answer)
        {
            IOidcProvider oidcProvider = CreateProviderFake();
            A.CallTo(() => oidcProvider.GetAuthorizationCode(A<Dictionary<string, string>>.Ignored)).Returns("myCode");
            A.CallTo(() => oidcProvider.AuthorizationFlow).Returns(AuthorizationFlow.AUTHORIZATION_CODE);
            A.CallTo(() => oidcProvider.RequestTokensAsync(A<string>.Ignored, A<string>.Ignored))
                .Returns(Task.FromResult(answer != null
                    ? TokenRequestResult.Succeeded(answer)
                    : TokenRequestResult.Failed(TokenRequestErrorKind.Unknown, "no answer")));
            return oidcProvider;
        }

        private IEnumerator ReceiveRedirect(OpenIDConnectService oidc, IRedirectServerListener serverListener,
            RedirectReceivedEventArgs redirectReceivedEventArgs = null)
        {
            Task task = oidc.OpenLoginPageAsync();
            yield return AsyncTest.WaitForTask(task);

            if (redirectReceivedEventArgs == null)
            {
                redirectReceivedEventArgs = A.Fake<RedirectReceivedEventArgs>();
            }
            serverListener.RedirectReceived += Raise.With(redirectReceivedEventArgs);

            oidc.Update();
        }

        [Test]
        public void Logout_AccessTokenSet_AccessTokenCleared()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.LoginWithAccessToken("abcd");

            oidc.Logout();
            Assert.IsNull(oidc.AccessToken);
        }

        [Test]
        public void Logout_TokensSet_TokensCleared()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.LoginWithAccessToken("abcd");

            oidc.Logout();

            Assert.IsNull(oidc.Tokens);
            Assert.IsFalse(oidc.IsLoggedIn);
        }

        [Test]
        public void LoginWithAccessToken_TokenGiven_TokensOnlyContainAccessToken()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();

            oidc.LoginWithAccessToken("abcd");

            Assert.IsNotNull(oidc.Tokens);
            Assert.AreEqual("abcd", oidc.Tokens.AccessToken);
            Assert.IsNull(oidc.Tokens.IdToken);
            Assert.IsNull(oidc.Tokens.RefreshToken);
            Assert.IsNull(oidc.Tokens.ExpiresAt);
        }

        [Test]
        public void LoginWithAccessToken_TokenGiven_EventRaisedWithTokens()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            LoginCompletedEventArgs receivedArgs = null;
            oidc.LoginCompleted += (sender, args) => receivedArgs = args;

            oidc.LoginWithAccessToken("abcd");

            Assert.IsNotNull(receivedArgs);
            Assert.AreSame(oidc.Tokens, receivedArgs.Tokens);
        }

        [Test]
        public void Logout_EventSubscribed_EventRaised()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            int events = 0;
            oidc.LogoutCompleted += delegate
            {
                events++;
            };

            oidc.Logout();
            Assert.AreEqual(1, events);
        }

        [Test]
        public void IsLoggedIn_Default_ReturnsFalse()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            Assert.IsFalse(oidc.IsLoggedIn);
        }

        [UnityTest]
        public IEnumerator IsLoggedIn_SuccessfulLogin_ReturnsTrue()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider oidcProvider = CreateProviderFake();
            A.CallTo(() => oidcProvider.GetAccessToken(A<Dictionary<string, string>>.Ignored)).Returns("myAccessToken");
            A.CallTo(() => oidcProvider.AuthorizationFlow).Returns(AuthorizationFlow.IMPLICIT);
            oidc.OidcProvider = oidcProvider;
            IRedirectServerListener serverListener = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = serverListener;

            Task task = oidc.OpenLoginPageAsync();
            yield return AsyncTest.WaitForTask(task);

            RedirectReceivedEventArgs redirectReceivedEventArgs = A.Fake<RedirectReceivedEventArgs>();
            serverListener.RedirectReceived += Raise.With(redirectReceivedEventArgs);

            oidc.Update();

            Assert.IsTrue(oidc.IsLoggedIn);
        }

        [UnityTest]
        public IEnumerator IsLoggedIn_SuccessfulLogout_ReturnsFalse()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider oidcProvider = CreateProviderFake();
            A.CallTo(() => oidcProvider.GetAccessToken(A<Dictionary<string, string>>.Ignored)).Returns("myAccessToken");
            A.CallTo(() => oidcProvider.AuthorizationFlow).Returns(AuthorizationFlow.IMPLICIT);
            oidc.OidcProvider = oidcProvider;
            IRedirectServerListener serverListener = A.Fake<IRedirectServerListener>();
            oidc.ServerListener = serverListener;

            Task task = oidc.OpenLoginPageAsync();
            yield return AsyncTest.WaitForTask(task);

            RedirectReceivedEventArgs redirectReceivedEventArgs = A.Fake<RedirectReceivedEventArgs>();
            serverListener.RedirectReceived += Raise.With(redirectReceivedEventArgs);

            oidc.Logout();

            Assert.IsFalse(oidc.IsLoggedIn);
        }

		[Test]
		public void LoginWithAccessToken_LoginCompletedEventRaised()
		{
			OpenIDConnectService oidc = new OpenIDConnectService();
			int events = 0;
			oidc.LoginCompleted += delegate
			{
				events++;
			};

			oidc.LoginWithAccessToken("myAccessToken");
			Assert.AreEqual(1, events);
		}

        [Test]
        public void LoginWithAccessToken_AccessTokenSet()
        {
			OpenIDConnectService oidc = new OpenIDConnectService();
            string accessToken = "myAccessToken";
			oidc.LoginWithAccessToken(accessToken);
			Assert.AreEqual(accessToken, oidc.AccessToken);
		}
	}
}
