using i5.Toolkit.Core.Editor.TestHelpers;
using i5.Toolkit.Core.OpenIDConnectClient;
using i5.Toolkit.Core.TestHelpers;
using NUnit.Framework;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.TestTools;

namespace i5.Toolkit.Core.Tests.OpenIDConnectClient
{
    public class RedirectServerListenerTests
    {
        /// <summary>
        /// Resets the scene to the standard test scene before executed each test
        /// </summary>
        [SetUp]
        public void ResetScene()
        {
            EditModeTestUtilities.ResetScene();
        }

        // servers that were started by a test; they are stopped after the test so that no port stays occupied
        private readonly List<RedirectServerListener> startedServers = new List<RedirectServerListener>();

        [TearDown]
        public void StopServers()
        {
            foreach (RedirectServerListener server in startedServers)
            {
                if (server.ServerActive)
                {
                    server.StopServerImmediately();
                }
            }
            startedServers.Clear();
        }

        private RedirectServerListener CreateServer()
        {
            RedirectServerListener rsl = new RedirectServerListener();
            startedServers.Add(rsl);
            return rsl;
        }

        [Test]
        public void StartServer_ServerOffline_ServerActiveTrue()
        {
            RedirectServerListener rsl = CreateServer();

            rsl.StartServer();

            Assert.IsTrue(rsl.ServerActive);
        }

        [Test]
        public void StartServer_PortInUse_ThrowsAndServerInactive()
        {
            TcpListener blocker = new TcpListener(IPAddress.Loopback, 0);
            blocker.Start();
            try
            {
                int port = ((IPEndPoint)blocker.LocalEndpoint).Port;
                RedirectServerListener rsl = CreateServer();
                rsl.ListeningUri = "http://127.0.0.1:" + port + "/";

                Assert.That(() => rsl.StartServer(), Throws.Exception);

                Assert.IsFalse(rsl.ServerActive);
            }
            finally
            {
                blocker.Stop();
            }
        }

        [Test]
        public void StartServer_AfterFailedStart_CanStartAgain()
        {
            TcpListener blocker = new TcpListener(IPAddress.Loopback, 0);
            blocker.Start();
            int port = ((IPEndPoint)blocker.LocalEndpoint).Port;
            RedirectServerListener rsl = CreateServer();
            rsl.ListeningUri = "http://127.0.0.1:" + port + "/";
            Assert.That(() => rsl.StartServer(), Throws.Exception);
            blocker.Stop();

            rsl.StartServer();

            Assert.IsTrue(rsl.ServerActive);
        }

        [UnityTest]
        public IEnumerator StartServer_UriWithoutTrailingSlash_ListeningUriAndRedirectUriUnchanged()
        {
            RedirectServerListener rsl = CreateServer();
            string uriWithSlash = rsl.GenerateListeningUri();
            string uri = uriWithSlash.TrimEnd('/');
            rsl.ListeningUri = uri;
            RedirectReceivedEventArgs received = null;
            rsl.RedirectReceived += (sender, args) => received = args;

            rsl.StartServer();

            // the login page and the token request must use exactly the URI that was configured
            Assert.IsTrue(rsl.ServerActive);
            Assert.AreEqual(uri, rsl.ListeningUri);

            Task<string> request = SendRequestAsync(uriWithSlash + "?code=abc");
            DateTime deadline = DateTime.UtcNow.AddSeconds(10);
            while (received == null && DateTime.UtcNow < deadline)
            {
                yield return null;
            }

            Assert.IsNotNull(received, "The redirect was not received in time");
            Assert.AreEqual(uri, received.RedirectUri);
            yield return AsyncTest.WaitForTask(request);
        }

        [Test]
        public void StartServer_InvalidUri_ThrowsAndServerInactive()
        {
            RedirectServerListener rsl = CreateServer();
            rsl.ListeningUri = "not a uri";

            Assert.That(() => rsl.StartServer(), Throws.Exception);

            Assert.IsFalse(rsl.ServerActive);
        }

        [Test]
        public void StopServerImmediately_ThenStartServer_ServerActiveAgain()
        {
            RedirectServerListener rsl = CreateServer();
            rsl.GenerateListeningUri();
            rsl.StartServer();
            rsl.StopServerImmediately();

            rsl.StartServer();

            Assert.IsTrue(rsl.ServerActive);
        }

        [UnityTest]
        public IEnumerator RedirectReceived_RequestSent_EventRaisedWithQueryParameters()
        {
            RedirectServerListener rsl = CreateServer();
            string uri = rsl.GenerateListeningUri();
            RedirectReceivedEventArgs received = null;
            rsl.RedirectReceived += (sender, args) => received = args;
            rsl.StartServer();

            Task<string> request = SendRequestAsync(uri + "?code=abc&state=xyz");

            DateTime deadline = DateTime.UtcNow.AddSeconds(10);
            while (received == null && DateTime.UtcNow < deadline)
            {
                yield return null;
            }

            Assert.IsNotNull(received, "The redirect was not received in time");
            Assert.AreEqual("abc", received.RedirectParameters["code"]);
            Assert.AreEqual("xyz", received.RedirectParameters["state"]);
            Assert.AreEqual(uri, received.RedirectUri);
            Assert.IsFalse(rsl.ServerActive);

            yield return AsyncTest.WaitForTask(request);
            StringAssert.Contains("Please return to the app", request.Result);
        }

        [UnityTest]
        public IEnumerator RedirectReceived_ServerStoppedBeforeRequest_NoEventRaised()
        {
            RedirectServerListener rsl = CreateServer();
            rsl.GenerateListeningUri();
            bool raised = false;
            rsl.RedirectReceived += (sender, args) => raised = true;
            rsl.StartServer();

            rsl.StopServerImmediately();

            // give the listener thread time to exit
            DateTime end = DateTime.UtcNow.AddSeconds(0.5);
            while (DateTime.UtcNow < end)
            {
                yield return null;
            }

            Assert.IsFalse(raised);
            Assert.IsFalse(rsl.ServerActive);
        }

        private static async Task<string> SendRequestAsync(string uri)
        {
            using (HttpClientHandler handler = new HttpClientHandler() { UseProxy = false })
            using (HttpClient client = new HttpClient(handler))
            {
                client.Timeout = TimeSpan.FromSeconds(10);
                return await client.GetStringAsync(uri);
            }
        }

        [Test]
        public void StartServer_ServerAlreadyRunning_WarningLogged()
        {
            RedirectServerListener rsl = CreateServer();
            rsl.StartServer();

            LogAssert.Expect(LogType.Warning, new Regex(@"\w*Server is already running\w*"));

            rsl.StartServer();
        }

        [Test]
        public void StopServerImmediately_ServerOffline_WarningLogged()
        {
            RedirectServerListener rsl = new RedirectServerListener();

            LogAssert.Expect(LogType.Warning, new Regex(@"\w*Server is already stopped\w*"));

            rsl.StopServerImmediately();
        }

        [Test]
        public void StopServerImmediately_ServerRunning_ServerActiveFalse()
        {
            RedirectServerListener rsl = CreateServer();
            rsl.StartServer();

            rsl.StopServerImmediately();
            Assert.IsFalse(rsl.ServerActive);
        }

        [Test]
        public void GenerateRedirectUri_DefaultSchema_StoresRedirectUri()
        {
            RedirectServerListener rsl = new RedirectServerListener();

            string generatedUri = rsl.GenerateListeningUri();

            Assert.AreEqual(generatedUri, rsl.ListeningUri);
        }

        [Test]
        public void GenerateRedirectUri_DefaultSchema_UsesHttpSchema()
        {
            RedirectServerListener rsl = new RedirectServerListener();

            string generatedUri = rsl.GenerateListeningUri();

            Assert.IsTrue(generatedUri.StartsWith("http://"));
        }

        [Test]
        public void GenerateRedirectUri_CustomSchema_UsesCustomSchema()
        {
            RedirectServerListener rsl = new RedirectServerListener();

            string generatedUri = rsl.GenerateListeningUri("test");

            Assert.IsTrue(generatedUri.StartsWith("test://"));
        }

        [Test]
        public void GenerateRedirectUri_DefaultSchema_ContainsPort()
        {
            RedirectServerListener rsl = new RedirectServerListener();

            string generatedUri = rsl.GenerateListeningUri();

            generatedUri = generatedUri.Replace("http://", "");

            Assert.IsTrue(generatedUri.Contains(":"));
        }
    }
}
