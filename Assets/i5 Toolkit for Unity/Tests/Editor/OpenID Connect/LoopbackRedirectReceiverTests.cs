using i5.Toolkit.Core.OpenIDConnectClient;
using NUnit.Framework;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine.TestTools;

namespace i5.Toolkit.Core.Tests.OpenIDConnectClient
{
    public class LoopbackRedirectReceiverTests
    {
        private readonly List<IRedirectSession> sessions = new List<IRedirectSession>();
        private readonly HttpClient client = new HttpClient();

        [TearDown]
        public void TearDown()
        {
            foreach (IRedirectSession session in sessions)
            {
                session.Dispose();
            }
            sessions.Clear();
        }

        private IRedirectSession Start(LoopbackRedirectReceiver receiver, string appRedirectUri = null)
        {
            IRedirectSession session = receiver.StartReceiving(appRedirectUri);
            sessions.Add(session);
            return session;
        }

        private static int GetFreePort()
        {
            TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }

        /// <summary>
        /// Waits for the task with a timeout so that a bug cannot hang the test run
        /// </summary>
        private static async Task<T> WithTimeout<T>(Task<T> task, int milliseconds = 5000)
        {
            Task finished = await Task.WhenAny(task, Task.Delay(milliseconds));
            if (finished != task)
            {
                throw new TimeoutException("The task did not complete in time.");
            }
            return await task;
        }

        [Test]
        public void StartReceiving_NoListeningUri_ReturnsLoopbackUriWithPort()
        {
            IRedirectSession session = Start(new LoopbackRedirectReceiver());

            Uri uri = new Uri(session.RedirectUri);
            Assert.AreEqual("http", uri.Scheme);
            Assert.AreEqual("127.0.0.1", uri.Host);
            Assert.Greater(uri.Port, 0);
        }

        [Test]
        public void StartReceiving_NoListeningUri_PropertyStaysNullAndSessionsGetUris()
        {
            LoopbackRedirectReceiver receiver = new LoopbackRedirectReceiver();

            IRedirectSession first = Start(receiver);
            IRedirectSession second = Start(receiver);

            Assert.IsNull(receiver.ListeningUri);
            Assert.AreNotEqual(first.RedirectUri, second.RedirectUri);
        }

        [Test]
        public void StartReceiving_ListeningUriWithoutTrailingSlash_StaysUnchanged()
        {
            string uri = "http://127.0.0.1:" + GetFreePort();
            LoopbackRedirectReceiver receiver = new LoopbackRedirectReceiver { ListeningUri = uri };

            IRedirectSession session = Start(receiver);

            Assert.AreEqual(uri, session.RedirectUri);
            Assert.AreEqual(uri, receiver.ListeningUri);
        }

        [Test]
        public void StartReceiving_PortInUse_Throws()
        {
            string uri = "http://127.0.0.1:" + GetFreePort() + "/";
            LoopbackRedirectReceiver receiver = new LoopbackRedirectReceiver { ListeningUri = uri };
            Start(receiver);

            Assert.Throws<HttpListenerException>(() => receiver.StartReceiving(null));
        }

        [Test]
        public async Task Wait_RequestWithQuery_ReturnsDecodedParametersAndRedirectUri()
        {
            IRedirectSession session = Start(new LoopbackRedirectReceiver());
            Task<RedirectReceivedEventArgs> task = session.WaitForRedirectAsync(CancellationToken.None);

            await client.GetAsync(session.RedirectUri + "?code=4%2F0A&state=x");
            RedirectReceivedEventArgs args = await WithTimeout(task);

            Assert.AreEqual("4/0A", args.RedirectParameters["code"]);
            Assert.AreEqual("x", args.RedirectParameters["state"]);
            Assert.AreEqual(session.RedirectUri, args.RedirectUri);
        }

        [Test]
        public async Task Wait_FaviconFirst_IgnoredAndRedirectStillCompletes()
        {
            IRedirectSession session = Start(new LoopbackRedirectReceiver());
            Task<RedirectReceivedEventArgs> task = session.WaitForRedirectAsync(CancellationToken.None);
            Uri baseUri = new Uri(session.RedirectUri);

            HttpResponseMessage favicon = await client.GetAsync(new Uri(baseUri, "/favicon.ico"));
            Assert.AreEqual(HttpStatusCode.NotFound, favicon.StatusCode);
            Assert.IsFalse(task.IsCompleted);

            await client.GetAsync(session.RedirectUri + "?code=abc");
            RedirectReceivedEventArgs args = await WithTimeout(task);

            Assert.AreEqual("abc", args.RedirectParameters["code"]);
        }

        [Test]
        public async Task Wait_AppRedirectUriGiven_ResponseContainsEncodedMetaRefresh()
        {
            IRedirectSession session = Start(new LoopbackRedirectReceiver(), "i5:/?a=1&b=2");
            Task<RedirectReceivedEventArgs> task = session.WaitForRedirectAsync(CancellationToken.None);

            string body = await (await client.GetAsync(session.RedirectUri + "?code=1")).Content.ReadAsStringAsync();
            await WithTimeout(task);

            StringAssert.Contains("<meta http-equiv=\"Refresh\" content=\"0; url = i5:/?a=1&amp;b=2\" />", body);
        }

        [Test]
        public async Task Wait_NoAppRedirectUri_DefaultPageWithoutRefresh()
        {
            IRedirectSession session = Start(new LoopbackRedirectReceiver());
            Task<RedirectReceivedEventArgs> task = session.WaitForRedirectAsync(CancellationToken.None);

            string body = await (await client.GetAsync(session.RedirectUri + "?code=1")).Content.ReadAsStringAsync();
            await WithTimeout(task);

            StringAssert.Contains("Please return to the app", body);
            StringAssert.DoesNotContain("Refresh", body);
        }

        [Test]
        public async Task Wait_ResponseStringSet_IsSent()
        {
            IRedirectSession session = Start(new LoopbackRedirectReceiver { ResponseString = "<html>custom</html>" }, "i5:/");
            Task<RedirectReceivedEventArgs> task = session.WaitForRedirectAsync(CancellationToken.None);

            string body = await (await client.GetAsync(session.RedirectUri + "?code=1")).Content.ReadAsStringAsync();
            await WithTimeout(task);

            Assert.AreEqual("<html>custom</html>", body);
        }

        [Test]
        public void Wait_Cancelled_ThrowsOperationCanceledExceptionAndPortFree()
        {
            string uri = "http://127.0.0.1:" + GetFreePort() + "/";
            LoopbackRedirectReceiver receiver = new LoopbackRedirectReceiver { ListeningUri = uri };
            IRedirectSession session = Start(receiver);
            CancellationTokenSource cts = new CancellationTokenSource();
            Task<RedirectReceivedEventArgs> task = session.WaitForRedirectAsync(cts.Token);

            cts.Cancel();

            AggregateException e = Assert.Throws<AggregateException>(() => task.Wait(5000));
            Assert.IsInstanceOf<OperationCanceledException>(e.InnerException);
            // the port is free again
            IRedirectSession again = null;
            Assert.DoesNotThrow(() => again = Start(receiver));
            Assert.IsNotNull(again);
        }

        [Test]
        public void Wait_DisposedWhileWaiting_ThrowsOperationCanceledException()
        {
            IRedirectSession session = Start(new LoopbackRedirectReceiver());
            Task<RedirectReceivedEventArgs> task = session.WaitForRedirectAsync(CancellationToken.None);

            session.Dispose();

            AggregateException e = Assert.Throws<AggregateException>(() => task.Wait(5000));
            Assert.IsInstanceOf<OperationCanceledException>(e.InnerException);
        }

        [Test]
        public void Dispose_Twice_DoesNotThrow()
        {
            IRedirectSession session = Start(new LoopbackRedirectReceiver());

            Assert.DoesNotThrow(() =>
            {
                session.Dispose();
                session.Dispose();
            });
        }

        [Test]
        public void Wait_Twice_ThrowsInvalidOperationException()
        {
            IRedirectSession session = Start(new LoopbackRedirectReceiver());
            session.WaitForRedirectAsync(CancellationToken.None);

            Task<RedirectReceivedEventArgs> second = session.WaitForRedirectAsync(CancellationToken.None);

            Assert.IsTrue(second.IsFaulted);
            Assert.IsInstanceOf<InvalidOperationException>(second.Exception.InnerException);
        }
    }
}
