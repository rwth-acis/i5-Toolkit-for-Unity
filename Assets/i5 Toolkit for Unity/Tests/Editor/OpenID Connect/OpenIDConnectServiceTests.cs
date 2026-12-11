using FakeItEasy;
using i5.Toolkit.Core.Editor.TestHelpers;
using i5.Toolkit.Core.Experimental.UnityAdapters;
using i5.Toolkit.Core.OpenIDConnectClient;
using i5.Toolkit.Core.ServiceCore;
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
        // result of the last login that was run by Login/ReceiveRedirect
        private LoginResult lastResult;

        /// <summary>
        /// Resets the scene to the standard test scene before executed each test
        /// </summary>
        [SetUp]
        public void ResetScene()
        {
            EditModeTestUtilities.ResetScene();
            lastResult = null;
        }

        [Test]
        public void RedirectReceiver_DefaultNotNull()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            Assert.NotNull(oidc.RedirectReceiver);
#if UNITY_EDITOR || UNITY_STANDALONE
            Assert.IsInstanceOf<LoopbackRedirectReceiver>(oidc.RedirectReceiver);
#endif
        }

        [Test]
        public void LoginTimeout_Default_Null()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            Assert.IsNull(oidc.LoginTimeout);
        }

        [Test]
        public void Cleanup_LoggedOut_DoesNotRaiseLogoutEvent()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();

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
        public IEnumerator LoginAsync_OpensLoginPageWithRedirectUriOfSession()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider provider = CreateCodeFlowProvider(new AbstractAuthorizationFlowAnswer() { access_token = "t" });
            oidc.OidcProvider = provider;
            FakeRedirectReceiver receiver = new FakeRedirectReceiver { RedirectUri = "http://127.0.0.1:1234" };
            oidc.RedirectReceiver = receiver;

            yield return ReceiveRedirect(oidc, receiver);

            A.CallTo(() => provider.OpenLoginPage(A<string[]>.Ignored, A<string>.That.IsEqualTo("http://127.0.0.1:1234")))
                .MustHaveHappened();
        }

        [UnityTest]
        public IEnumerator LoginAsync_RedirectUriSet_PassedToReceiver()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.OidcProvider = CreateCodeFlowProvider(new AbstractAuthorizationFlowAnswer() { access_token = "t" });
            oidc.RedirectURI = "i5:/";
            FakeRedirectReceiver receiver = new FakeRedirectReceiver();
            oidc.RedirectReceiver = receiver;

            yield return ReceiveRedirect(oidc, receiver);

            Assert.AreEqual("i5:/", receiver.ReceivedAppRedirectUri);
        }

        [UnityTest]
        public IEnumerator LoginAsync_TokenRequestUsesRedirectUriOfRedirect()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider provider = CreateCodeFlowProvider(new AbstractAuthorizationFlowAnswer() { access_token = "t" });
            oidc.OidcProvider = provider;
            FakeRedirectReceiver receiver = new FakeRedirectReceiver();
            oidc.RedirectReceiver = receiver;

            yield return ReceiveRedirect(oidc, receiver,
                new RedirectReceivedEventArgs(new Dictionary<string, string>(), "http://127.0.0.1:4321/"));

            A.CallTo(() => provider.RequestTokensAsync("myCode", "http://127.0.0.1:4321/")).MustHaveHappenedOnceExactly();
        }

        [UnityTest]
        public IEnumerator LoginAsync_OidcProviderNull_LoginFailedConfigurationError()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.OidcProvider = null;
            oidc.RedirectReceiver = new FakeRedirectReceiver();
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            LogAssert.Expect(LogType.Error, new Regex(@"\w*OIDC provider is not set\w*"));

            yield return Login(oidc);

            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(LoginFailureReason.ConfigurationError, failures[0].Reason);
            Assert.IsFalse(lastResult.Success);
            Assert.AreSame(failures[0], lastResult.Failure);
        }

        [UnityTest]
        public IEnumerator LoginAsync_ReceiverNull_LoginFailedConfigurationError()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.OidcProvider = CreateProviderFake();
            oidc.RedirectReceiver = null;
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            LogAssert.Expect(LogType.Error, new Regex(@"No redirect receiver is available"));

            yield return Login(oidc);

            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(LoginFailureReason.ConfigurationError, failures[0].Reason);
            Assert.AreSame(failures[0], lastResult.Failure);
        }

        [UnityTest]
        public IEnumerator LoginAsync_EndpointsEmpty_LoginFailedAndReceiverNotStarted()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider provider = A.Fake<IOidcProvider>();
            A.CallTo(() => provider.InitializeEndpointsAsync())
                .Returns(Task.FromResult(new EndpointsData("", "", "")));
            oidc.OidcProvider = provider;
            FakeRedirectReceiver receiver = new FakeRedirectReceiver();
            oidc.RedirectReceiver = receiver;
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            LogAssert.Expect(LogType.Error, new Regex(@"endpoints of the OpenID Connect provider could not be fetched"));

            yield return Login(oidc);

            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(LoginFailureReason.EndpointsUnavailable, failures[0].Reason);
            Assert.AreEqual(0, receiver.StartCalls);
            A.CallTo(() => provider.OpenLoginPage(A<string[]>.Ignored, A<string>.Ignored)).MustNotHaveHappened();
        }

        [UnityTest]
        public IEnumerator LoginAsync_EndpointsNull_LoginFailedEndpointsUnavailable()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider provider = A.Fake<IOidcProvider>();
            A.CallTo(() => provider.InitializeEndpointsAsync()).Returns(Task.FromResult<EndpointsData>(null));
            oidc.OidcProvider = provider;
            oidc.RedirectReceiver = new FakeRedirectReceiver();
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            LogAssert.Expect(LogType.Error, new Regex(@"endpoints of the OpenID Connect provider could not be fetched"));

            yield return Login(oidc);

            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(LoginFailureReason.EndpointsUnavailable, failures[0].Reason);
        }

        [UnityTest]
        public IEnumerator LoginAsync_EndpointsThrow_LoginFailedWithException()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider provider = A.Fake<IOidcProvider>();
            InvalidOperationException exception = new InvalidOperationException("simulated discovery error");
            A.CallTo(() => provider.InitializeEndpointsAsync()).Throws(exception);
            oidc.OidcProvider = provider;
            FakeRedirectReceiver receiver = new FakeRedirectReceiver();
            oidc.RedirectReceiver = receiver;
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            LogAssert.Expect(LogType.Error, new Regex(@"simulated discovery error"));

            yield return Login(oidc);

            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(LoginFailureReason.EndpointsUnavailable, failures[0].Reason);
            Assert.AreSame(exception, failures[0].Exception);
            Assert.AreEqual(0, receiver.StartCalls);
        }

        [UnityTest]
        public IEnumerator LoginAsync_StartReceivingThrows_LoginFailedRedirectReceiverFailed()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider provider = CreateProviderFake();
            oidc.OidcProvider = provider;
            InvalidOperationException exception = new InvalidOperationException("port in use");
            oidc.RedirectReceiver = new FakeRedirectReceiver { StartException = exception };
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            LogAssert.Expect(LogType.Error, new Regex(@"port in use"));

            yield return Login(oidc);

            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(LoginFailureReason.RedirectReceiverFailed, failures[0].Reason);
            Assert.AreSame(exception, failures[0].Exception);
            A.CallTo(() => provider.OpenLoginPage(A<string[]>.Ignored, A<string>.Ignored)).MustNotHaveHappened();
        }

        [UnityTest]
        public IEnumerator LoginAsync_OpenLoginPageThrows_LoginFailedAndSessionDisposed()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider provider = CreateProviderFake();
            InvalidOperationException exception = new InvalidOperationException("browser failed");
            A.CallTo(() => provider.OpenLoginPage(A<string[]>.Ignored, A<string>.Ignored)).Throws(exception);
            oidc.OidcProvider = provider;
            FakeRedirectReceiver receiver = new FakeRedirectReceiver();
            oidc.RedirectReceiver = receiver;
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            LogAssert.Expect(LogType.Error, new Regex(@"browser failed"));

            yield return Login(oidc);

            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(LoginFailureReason.UnexpectedException, failures[0].Reason);
            Assert.AreSame(exception, failures[0].Exception);
            Assert.AreEqual(1, receiver.Session.DisposeCalls);
        }

        [UnityTest]
        public IEnumerator LoginAsync_Completed_SessionDisposed()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.OidcProvider = CreateCodeFlowProvider(new AbstractAuthorizationFlowAnswer() { access_token = "t" });
            FakeRedirectReceiver receiver = new FakeRedirectReceiver();
            oidc.RedirectReceiver = receiver;

            yield return ReceiveRedirect(oidc, receiver);

            Assert.AreEqual(1, receiver.Session.DisposeCalls);
        }

        [UnityTest]
        public IEnumerator LoginAsync_WaitForRedirectThrows_LoginFailedUnexpectedException()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.OidcProvider = CreateProviderFake();
            InvalidOperationException exception = new InvalidOperationException("listener broke");
            oidc.RedirectReceiver = new FakeRedirectReceiver { WaitException = exception };
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            LogAssert.Expect(LogType.Error, new Regex(@"listener broke"));

            yield return Login(oidc);

            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(LoginFailureReason.UnexpectedException, failures[0].Reason);
            Assert.AreSame(exception, failures[0].Exception);
        }

        [UnityTest]
        public IEnumerator LoginAsync_Success_ResultAndEventCarrySameTokens()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.OidcProvider = CreateCodeFlowProvider(new AbstractAuthorizationFlowAnswer() { access_token = "myAccessToken" });
            FakeRedirectReceiver receiver = new FakeRedirectReceiver();
            oidc.RedirectReceiver = receiver;
            LoginCompletedEventArgs received = null;
            oidc.LoginCompleted += (s, a) => received = a;

            yield return ReceiveRedirect(oidc, receiver);

            Assert.IsTrue(lastResult.Success);
            Assert.IsNull(lastResult.Failure);
            Assert.AreSame(oidc.Tokens, lastResult.Tokens);
            Assert.AreSame(received.Tokens, lastResult.Tokens);
            Assert.AreEqual("myAccessToken", lastResult.Tokens.AccessToken);
        }

        [UnityTest]
        public IEnumerator LoginAsync_Cancelled_LoginFailedEventPayloadIsResultFailure()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.OidcProvider = CreateProviderFake();
            FakeRedirectReceiver receiver = new FakeRedirectReceiver { Redirect = null };
            oidc.RedirectReceiver = receiver;
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);
            CancellationTokenSource cts = new CancellationTokenSource();

            Task<LoginResult> task = oidc.LoginAsync(cts.Token);
            yield return null;
            Assert.IsFalse(task.IsCompleted);
            cts.Cancel();
            yield return AsyncTest.WaitForTask(task);

            Assert.IsFalse(task.Result.Success);
            Assert.AreEqual(LoginFailureReason.Cancelled, task.Result.Failure.Reason);
            Assert.AreEqual(1, failures.Count);
            Assert.AreSame(failures[0], task.Result.Failure);
            Assert.AreEqual(1, receiver.Session.DisposeCalls);
        }

        [UnityTest]
        public IEnumerator LoginAsync_CallerTokenAlreadyCancelled_ResultCancelledAndNoPageOpened()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider provider = CreateProviderFake();
            oidc.OidcProvider = provider;
            oidc.RedirectReceiver = new FakeRedirectReceiver { Redirect = null };
            CancellationTokenSource cts = new CancellationTokenSource();
            cts.Cancel();

            Task<LoginResult> task = oidc.LoginAsync(cts.Token);
            yield return AsyncTest.WaitForTask(task);

            Assert.AreEqual(LoginFailureReason.Cancelled, task.Result.Failure.Reason);
            A.CallTo(() => provider.OpenLoginPage(A<string[]>.Ignored, A<string>.Ignored)).MustNotHaveHappened();
        }

        [UnityTest]
        public IEnumerator CancelLogin_Waiting_ResultCancelled()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.OidcProvider = CreateProviderFake();
            oidc.RedirectReceiver = new FakeRedirectReceiver { Redirect = null };
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            Task<LoginResult> task = oidc.LoginAsync();
            yield return null;
            oidc.CancelLogin();
            yield return AsyncTest.WaitForTask(task);

            Assert.AreEqual(LoginFailureReason.Cancelled, task.Result.Failure.Reason);
            Assert.AreEqual(1, failures.Count);
        }

        [UnityTest]
        public IEnumerator CancelLogin_DuringTokenExchange_ResultCancelledAndNotLoggedIn()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            TaskCompletionSource<TokenRequestResult> exchange = new TaskCompletionSource<TokenRequestResult>();
            oidc.OidcProvider = CreateBlockingCodeFlowProvider(exchange);
            oidc.RedirectReceiver = new FakeRedirectReceiver();
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);
            int completed = 0;
            oidc.LoginCompleted += delegate { completed++; };

            Task<LoginResult> task = oidc.LoginAsync();
            yield return null;
            Assert.IsFalse(task.IsCompleted, "The token exchange should still be running.");
            oidc.CancelLogin();
            exchange.SetResult(TokenRequestResult.Succeeded(new AbstractAuthorizationFlowAnswer() { access_token = "t" }));
            yield return AsyncTest.WaitForTask(task);

            Assert.IsFalse(task.Result.Success);
            Assert.AreEqual(LoginFailureReason.Cancelled, task.Result.Failure.Reason);
            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(0, completed);
            Assert.IsFalse(oidc.IsLoggedIn);
        }

        [UnityTest]
        public IEnumerator LoginAsync_SecondAttemptDuringTokenExchangeOfFirst_FirstDoesNotLogIn()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            TaskCompletionSource<TokenRequestResult> exchange = new TaskCompletionSource<TokenRequestResult>();
            oidc.OidcProvider = CreateBlockingCodeFlowProvider(exchange);
            FakeRedirectReceiver receiver = new FakeRedirectReceiver();
            oidc.RedirectReceiver = receiver;
            int completed = 0;
            oidc.LoginCompleted += delegate { completed++; };

            Task<LoginResult> first = oidc.LoginAsync();
            yield return null;
            Assert.IsFalse(first.IsCompleted, "The token exchange should still be running.");
            // the second attempt waits for its redirect
            receiver.Redirect = null;
            Task<LoginResult> second = oidc.LoginAsync();
            exchange.SetResult(TokenRequestResult.Succeeded(new AbstractAuthorizationFlowAnswer() { access_token = "t" }));
            yield return AsyncTest.WaitForTask(first);

            Assert.AreEqual(LoginFailureReason.Cancelled, first.Result.Failure.Reason);
            Assert.AreEqual(0, completed);
            Assert.IsFalse(oidc.IsLoggedIn);

            oidc.CancelLogin();
            yield return AsyncTest.WaitForTask(second);
        }

        [UnityTest]
        public IEnumerator Cleanup_DuringTokenExchange_NotLoggedInAfterwards()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            TaskCompletionSource<TokenRequestResult> exchange = new TaskCompletionSource<TokenRequestResult>();
            oidc.OidcProvider = CreateBlockingCodeFlowProvider(exchange);
            oidc.RedirectReceiver = new FakeRedirectReceiver();

            Task<LoginResult> task = oidc.LoginAsync();
            yield return null;
            oidc.Cleanup();
            exchange.SetResult(TokenRequestResult.Succeeded(new AbstractAuthorizationFlowAnswer() { access_token = "t" }));
            yield return AsyncTest.WaitForTask(task);

            Assert.AreEqual(LoginFailureReason.Cancelled, task.Result.Failure.Reason);
            Assert.IsFalse(oidc.IsLoggedIn);
        }

        [UnityTest]
        public IEnumerator LoginAsync_TimeoutDuringTokenExchange_ResultTimeout()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            TaskCompletionSource<TokenRequestResult> exchange = new TaskCompletionSource<TokenRequestResult>();
            oidc.OidcProvider = CreateBlockingCodeFlowProvider(exchange);
            oidc.RedirectReceiver = new FakeRedirectReceiver();
            oidc.LoginTimeout = TimeSpan.FromMilliseconds(50);

            LogAssert.Expect(LogType.Error, new Regex(@"not completed within"));

            Task<LoginResult> task = oidc.LoginAsync();
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < 0.2f)
            {
                yield return null;
            }
            exchange.SetResult(TokenRequestResult.Succeeded(new AbstractAuthorizationFlowAnswer() { access_token = "t" }));
            yield return AsyncTest.WaitForTask(task);

            Assert.AreEqual(LoginFailureReason.Timeout, task.Result.Failure.Reason);
            Assert.IsFalse(oidc.IsLoggedIn);
        }

        [Test]
        public void CancelLogin_NothingPending_NoEvent()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);
            int completed = 0;
            oidc.LoginCompleted += delegate { completed++; };

            Assert.DoesNotThrow(() => oidc.CancelLogin());

            Assert.AreEqual(0, failures.Count);
            Assert.AreEqual(0, completed);
        }

        [UnityTest]
        public IEnumerator LoginAsync_TimeoutElapsed_ResultTimeout()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.OidcProvider = CreateProviderFake();
            FakeRedirectReceiver receiver = new FakeRedirectReceiver { Redirect = null };
            oidc.RedirectReceiver = receiver;
            oidc.LoginTimeout = TimeSpan.FromMilliseconds(50);
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            LogAssert.Expect(LogType.Error, new Regex(@"not completed within"));

            Task<LoginResult> task = oidc.LoginAsync();
            yield return AsyncTest.WaitForTask(task);

            Assert.AreEqual(LoginFailureReason.Timeout, task.Result.Failure.Reason);
            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(1, receiver.Session.DisposeCalls);
        }

        [UnityTest]
        public IEnumerator LoginAsync_TimeoutClearedWhileWaiting_ResultTimeout()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.OidcProvider = CreateProviderFake();
            oidc.RedirectReceiver = new FakeRedirectReceiver { Redirect = null };
            oidc.LoginTimeout = TimeSpan.FromMilliseconds(200);

            LogAssert.Expect(LogType.Error, new Regex(@"not completed within 0[.,]2 seconds"));

            Task<LoginResult> task = oidc.LoginAsync();
            yield return null;
            Assert.IsFalse(task.IsCompleted);
            // the attempt keeps the timeout it was started with
            oidc.LoginTimeout = null;
            yield return AsyncTest.WaitForTask(task);

            Assert.AreEqual(LoginFailureReason.Timeout, task.Result.Failure.Reason);
        }

        [UnityTest]
        public IEnumerator LoginAsync_TimeoutNotElapsed_Succeeds()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.OidcProvider = CreateCodeFlowProvider(new AbstractAuthorizationFlowAnswer() { access_token = "t" });
            FakeRedirectReceiver receiver = new FakeRedirectReceiver();
            oidc.RedirectReceiver = receiver;
            oidc.LoginTimeout = TimeSpan.FromSeconds(30);

            yield return ReceiveRedirect(oidc, receiver);

            Assert.IsTrue(lastResult.Success);
        }

        [UnityTest]
        public IEnumerator LoginAsync_SecondAttemptWhileFirstWaits_FirstCancelledSecondSucceeds()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.OidcProvider = CreateCodeFlowProvider(new AbstractAuthorizationFlowAnswer() { access_token = "t" });
            FakeRedirectReceiver receiver = new FakeRedirectReceiver { Redirect = null };
            oidc.RedirectReceiver = receiver;
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            Task<LoginResult> first = oidc.LoginAsync();
            yield return null;
            Assert.IsFalse(first.IsCompleted);

            receiver.Redirect = A.Fake<RedirectReceivedEventArgs>();
            Task<LoginResult> second = oidc.LoginAsync();
            yield return AsyncTest.WaitForTask(first);
            yield return AsyncTest.WaitForTask(second);

            Assert.IsFalse(first.Result.Success);
            Assert.AreEqual(LoginFailureReason.Cancelled, first.Result.Failure.Reason);
            Assert.IsTrue(second.Result.Success);
            Assert.AreEqual(1, failures.Count);
            Assert.IsTrue(oidc.IsLoggedIn);
        }

        [UnityTest]
        public IEnumerator Cleanup_LoginWaiting_ResultCancelled()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.OidcProvider = CreateProviderFake();
            oidc.RedirectReceiver = new FakeRedirectReceiver { Redirect = null };

            Task<LoginResult> task = oidc.LoginAsync();
            yield return null;
            oidc.Cleanup();
            yield return AsyncTest.WaitForTask(task);

            Assert.AreEqual(LoginFailureReason.Cancelled, task.Result.Failure.Reason);
        }

        [UnityTest]
        public IEnumerator LoginAsync_LoginCompletedHandlerThrows_ResultStillSuccess()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.OidcProvider = CreateCodeFlowProvider(new AbstractAuthorizationFlowAnswer() { access_token = "t" });
            FakeRedirectReceiver receiver = new FakeRedirectReceiver();
            oidc.RedirectReceiver = receiver;
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);
            oidc.LoginCompleted += delegate { throw new InvalidOperationException("subscriber failed"); };

            LogAssert.Expect(LogType.Error, new Regex(@"subscriber failed"));

            yield return ReceiveRedirect(oidc, receiver);

            Assert.IsTrue(lastResult.Success);
            Assert.AreEqual(0, failures.Count);
            Assert.IsTrue(oidc.IsLoggedIn);
        }

        [UnityTest]
        public IEnumerator LoginAsync_CalledFromOtherThread_EventRaisedOnStoredContext()
        {
            RecordingSynchronizationContext context = new RecordingSynchronizationContext();
            SynchronizationContext previousContext = SynchronizationContext.Current;
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.OidcProvider = CreateCodeFlowProvider(new AbstractAuthorizationFlowAnswer() { access_token = "t" });
            FakeRedirectReceiver receiver = new FakeRedirectReceiver { Redirect = A.Fake<RedirectReceivedEventArgs>() };
            oidc.RedirectReceiver = receiver;
            try
            {
                SynchronizationContext.SetSynchronizationContext(context);
                oidc.Initialize(A.Fake<IServiceManager>());
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previousContext);
            }
            // the context is restored on the thread pool: the call comes from a thread without a context
            Task<LoginResult> task = Task.Run(() => oidc.LoginAsync());
            float start = Time.realtimeSinceStartup;
            while (!task.IsCompleted && Time.realtimeSinceStartup - start < 5f)
            {
                yield return null;
            }

            Assert.IsTrue(task.IsCompleted, "The login did not complete.");
            Assert.IsTrue(task.Result.Success);
            Assert.GreaterOrEqual(context.PostCount, 1, "LoginAsync did not switch to the stored context.");
        }

        [UnityTest]
        public IEnumerator Initialize_DeepLinkReceiverAndStartLinkMatches_WarningLoggedAndNothingProcessed()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            IOidcProvider provider = CreateCodeFlowProvider(new AbstractAuthorizationFlowAnswer() { access_token = "t" });
            oidc.OidcProvider = provider;
            oidc.RedirectURI = "i5:/";
            IApplication application = A.Fake<IApplication>();
            A.CallTo(() => application.AbsoluteURL).Returns("i5:/?code=old");
            oidc.RedirectReceiver = new DeepLinkRedirectReceiver { ApplicationAPI = application };

            LogAssert.Expect(LogType.Warning, new Regex(@"started by a login redirect"));

            oidc.Initialize(A.Fake<IServiceManager>());
            yield return null;

            A.CallTo(() => provider.RequestTokensAsync(A<string>.Ignored, A<string>.Ignored)).MustNotHaveHappened();
            Assert.IsFalse(oidc.IsLoggedIn);
        }

        private class RecordingSynchronizationContext : SynchronizationContext
        {
            public int PostCount { get; private set; }

            public override void Post(SendOrPostCallback d, object state)
            {
                PostCount++;
                d(state);
            }
        }

        /// <summary>
        /// Receiver fake that is configured by the test. By default, it delivers a fake redirect immediately.
        /// If <see cref="Redirect"/> is null, the session waits until it is cancelled.
        /// </summary>
        private class FakeRedirectReceiver : IRedirectReceiver
        {
            public RedirectReceivedEventArgs Redirect { get; set; } = A.Fake<RedirectReceivedEventArgs>();
            public string RedirectUri { get; set; } = "http://127.0.0.1:1234/";
            public Exception StartException { get; set; }
            public Exception WaitException { get; set; }
            public string ReceivedAppRedirectUri { get; private set; }
            public int StartCalls { get; private set; }
            public FakeSession Session { get; private set; }

            public IRedirectSession StartReceiving(string appRedirectUri)
            {
                StartCalls++;
                ReceivedAppRedirectUri = appRedirectUri;
                if (StartException != null)
                {
                    throw StartException;
                }
                Session = new FakeSession(this);
                return Session;
            }
        }

        private class FakeSession : IRedirectSession
        {
            private readonly FakeRedirectReceiver owner;
            public int DisposeCalls { get; private set; }
            public string RedirectUri => owner.RedirectUri;

            public FakeSession(FakeRedirectReceiver owner)
            {
                this.owner = owner;
            }

            public async Task<RedirectReceivedEventArgs> WaitForRedirectAsync(CancellationToken cancellationToken)
            {
                if (owner.WaitException != null)
                {
                    throw owner.WaitException;
                }
                if (owner.Redirect != null)
                {
                    return owner.Redirect;
                }
                // throws a TaskCanceledException (an OperationCanceledException) when the token is cancelled
                await Task.Delay(Timeout.Infinite, cancellationToken);
                return null;
            }

            public void Dispose()
            {
                DisposeCalls++;
            }
        }

        /// <summary>
        /// Runs a login without a redirect fake setup and stores the result in lastResult
        /// </summary>
        private IEnumerator Login(OpenIDConnectService oidc)
        {
            Task<LoginResult> task = oidc.LoginAsync();
            yield return AsyncTest.WaitForTask(task);
            lastResult = task.Result;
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
            FakeRedirectReceiver receiver = new FakeRedirectReceiver();
            oidc.RedirectReceiver = receiver;

            yield return ReceiveRedirect(oidc, receiver);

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
            FakeRedirectReceiver receiver = new FakeRedirectReceiver();
            oidc.RedirectReceiver = receiver;

            yield return ReceiveRedirect(oidc, receiver);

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
            FakeRedirectReceiver receiver = new FakeRedirectReceiver();
            oidc.RedirectReceiver = receiver;

            yield return ReceiveRedirect(oidc, receiver);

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
            FakeRedirectReceiver receiver = new FakeRedirectReceiver();
            oidc.RedirectReceiver = receiver;

            LogAssert.Expect(LogType.Error, new Regex(@"\w*This is a simulated fail\w*"));

            yield return ReceiveRedirect(oidc, receiver);

            A.CallTo(() => oidcProvider.ParametersContainError(A<Dictionary<string, string>>.Ignored, out errorMsg))
                .MustHaveHappenedOnceExactly();
            Assert.IsTrue(string.IsNullOrEmpty(oidc.AccessToken));
            Assert.AreEqual(LoginFailureReason.ProviderError, lastResult.Failure.Reason);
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
            FakeRedirectReceiver receiver = new FakeRedirectReceiver();
            oidc.RedirectReceiver = receiver;

            int eventCalls = 0;
            oidc.LoginCompleted += delegate
            {
                eventCalls++;
            };

            yield return ReceiveRedirect(oidc, receiver);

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
            FakeRedirectReceiver serverListener = new FakeRedirectReceiver();
            oidc.RedirectReceiver = serverListener;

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
            FakeRedirectReceiver serverListener = new FakeRedirectReceiver();
            oidc.RedirectReceiver = serverListener;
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
            FakeRedirectReceiver serverListener = new FakeRedirectReceiver();
            oidc.RedirectReceiver = serverListener;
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
            FakeRedirectReceiver serverListener = new FakeRedirectReceiver();
            oidc.RedirectReceiver = serverListener;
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
            FakeRedirectReceiver serverListener = new FakeRedirectReceiver();
            oidc.RedirectReceiver = serverListener;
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
            FakeRedirectReceiver serverListener = new FakeRedirectReceiver();
            oidc.RedirectReceiver = serverListener;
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
            FakeRedirectReceiver serverListener = new FakeRedirectReceiver();
            oidc.RedirectReceiver = serverListener;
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
            FakeRedirectReceiver serverListener = new FakeRedirectReceiver();
            oidc.RedirectReceiver = serverListener;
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
            oidc.OidcProvider = null;
            oidc.RedirectReceiver = new FakeRedirectReceiver();
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            LogAssert.Expect(LogType.Error, new Regex(@"OIDC provider is not set"));

            yield return Login(oidc);

            Assert.AreEqual(1, failures.Count);
            Assert.AreEqual(LoginFailureReason.ConfigurationError, failures[0].Reason);
        }

        [UnityTest]
        public IEnumerator OnRedirect_Success_LoginFailedNotRaised()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.OidcProvider = CreateCodeFlowProvider(new AbstractAuthorizationFlowAnswer() { access_token = "myAccessToken" });
            FakeRedirectReceiver serverListener = new FakeRedirectReceiver();
            oidc.RedirectReceiver = serverListener;
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);

            yield return ReceiveRedirect(oidc, serverListener);

            Assert.AreEqual(0, failures.Count);
            Assert.IsTrue(oidc.IsLoggedIn);
        }

        [UnityTest]
        public IEnumerator LoginAsync_ThroughInterface_LoginCompletedRaisedAndResultReturned()
        {
            OpenIDConnectService service = new OpenIDConnectService();
            service.OidcProvider = CreateCodeFlowProvider(new AbstractAuthorizationFlowAnswer() { access_token = "myAccessToken" });
            service.RedirectReceiver = new FakeRedirectReceiver();
            // everything must be available on the interface
            IOpenIDConnectService oidc = service;
            int completedCalls = 0;
            int failedCalls = 0;
            oidc.LoginCompleted += delegate { completedCalls++; };
            oidc.LoginFailed += delegate { failedCalls++; };
            oidc.LoginTimeout = TimeSpan.FromSeconds(30);
            Assert.IsNotNull(oidc.RedirectReceiver);

            Task<LoginResult> task = oidc.LoginAsync(CancellationToken.None);
            yield return AsyncTest.WaitForTask(task);
            oidc.CancelLogin();

            Assert.IsTrue(task.Result.Success);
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
            FakeRedirectReceiver serverListener = new FakeRedirectReceiver();
            oidc.RedirectReceiver = serverListener;
            List<LoginFailedEventArgs> failures = CollectFailures(oidc);
            int completedCalls = 0;
            oidc.LoginCompleted += delegate { completedCalls++; };

            LogAssert.Expect(LogType.Error, new Regex(@"The token request failed: offline"));

            yield return ReceiveRedirect(oidc, serverListener);
            Assert.AreEqual(1, failures.Count);
            Assert.IsFalse(oidc.IsLoggedIn);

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
            FakeRedirectReceiver serverListener = new FakeRedirectReceiver();
            oidc.RedirectReceiver = serverListener;
            oidc.LoginWithAccessToken("existingToken");
            OidcTokens tokensBefore = oidc.Tokens;

            LogAssert.Expect(LogType.Error, new Regex(@"The token request failed"));

            yield return ReceiveRedirect(oidc, serverListener);

            Assert.AreSame(tokensBefore, oidc.Tokens);
            Assert.AreEqual("existingToken", oidc.AccessToken);
        }

        [UnityTest]
        public IEnumerator OnRedirect_ProviderWithDefaultImplementation_LogsIn()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.OidcProvider = new TokenOnlyOidcProvider() { AccessTokenToReturn = "myAccessToken" };
            FakeRedirectReceiver serverListener = new FakeRedirectReceiver();
            oidc.RedirectReceiver = serverListener;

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
            FakeRedirectReceiver serverListener = new FakeRedirectReceiver();
            oidc.RedirectReceiver = serverListener;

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

        /// <summary>
        /// Creates a code flow provider whose token request only completes when the test completes the given source
        /// </summary>
        private IOidcProvider CreateBlockingCodeFlowProvider(TaskCompletionSource<TokenRequestResult> exchange)
        {
            IOidcProvider oidcProvider = CreateProviderFake();
            A.CallTo(() => oidcProvider.GetAuthorizationCode(A<Dictionary<string, string>>.Ignored)).Returns("myCode");
            A.CallTo(() => oidcProvider.AuthorizationFlow).Returns(AuthorizationFlow.AUTHORIZATION_CODE);
            A.CallTo(() => oidcProvider.RequestTokensAsync(A<string>.Ignored, A<string>.Ignored)).Returns(exchange.Task);
            return oidcProvider;
        }

        private IEnumerator ReceiveRedirect(OpenIDConnectService oidc, FakeRedirectReceiver receiver,
            RedirectReceivedEventArgs redirectReceivedEventArgs = null)
        {
            receiver.Redirect = redirectReceivedEventArgs ?? A.Fake<RedirectReceivedEventArgs>();
            yield return Login(oidc);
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
        public void LoginWithAccessToken_HandlerThrows_ExceptionLoggedAndOtherHandlersCalled()
        {
            OpenIDConnectService oidc = new OpenIDConnectService();
            oidc.LoginCompleted += delegate { throw new InvalidOperationException("subscriber failed"); };
            LoginCompletedEventArgs receivedArgs = null;
            oidc.LoginCompleted += (sender, args) => receivedArgs = args;

            LogAssert.Expect(LogType.Error, new Regex(@"subscriber failed"));

            Assert.DoesNotThrow(() => oidc.LoginWithAccessToken("abcd"));

            Assert.IsTrue(oidc.IsLoggedIn);
            Assert.IsNotNull(receivedArgs);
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
            FakeRedirectReceiver serverListener = new FakeRedirectReceiver();
            oidc.RedirectReceiver = serverListener;

            yield return ReceiveRedirect(oidc, serverListener);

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
            FakeRedirectReceiver serverListener = new FakeRedirectReceiver();
            oidc.RedirectReceiver = serverListener;

            yield return ReceiveRedirect(oidc, serverListener);
            Assert.IsTrue(oidc.IsLoggedIn);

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
