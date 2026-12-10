using FakeItEasy;
using i5.Toolkit.Core.Experimental.UnityAdapters;
using i5.Toolkit.Core.OpenIDConnectClient;
using NUnit.Framework;
using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.TestTools;
using System.Text.RegularExpressions;

namespace i5.Toolkit.Core.Tests.OpenIDConnectClient
{
    public class DeepLinkRedirectReceiverTests
    {
        private IApplication application;
        private DeepLinkRedirectReceiver receiver;

        [SetUp]
        public void SetUp()
        {
            application = A.Fake<IApplication>();
            receiver = new DeepLinkRedirectReceiver { ApplicationAPI = application };
        }

        // do not block the main thread here: the continuation of the awaited task needs it
        private static async Task AssertCancelledAsync(Task task)
        {
            try
            {
                await task;
            }
            catch (OperationCanceledException)
            {
                return;
            }
            Assert.Fail("The task was not cancelled.");
        }

        private void RaiseLink(string link)
        {
            application.DeepLinkActivated += Raise.With(null, link);
        }

        [TestCase("i5:/", "i5:/?code=1", true)]
        [TestCase("i5:/", "i5:///?code=1", true)]
        [TestCase("i5:/", "I5:/?code=1", true)]
        [TestCase("i5:/", "i5:/", true)]
        [TestCase("i5:/login", "i5://login?code=1", true)]
        [TestCase("i5:/login", "i5:/login/?code=1", true)]
        [TestCase("i5:/login", "i5:/Login?code=1", true)]
        [TestCase("i5:/", "i5:/login?code=1", false)]
        [TestCase("i5:/login", "i5:/?code=1", false)]
        [TestCase("i5:/", "other:/?code=1", false)]
        [TestCase("i5:/", "garbage", false)]
        [TestCase("i5:/", "", false)]
        [TestCase("i5:/", null, false)]
        [TestCase("", "i5:/?code=1", false)]
        [TestCase(null, "i5:/?code=1", false)]
        [TestCase("i5:/", "i5:/#code=1", true)]
        [TestCase("com.i5.app:/", "com.i5.app:/?code=1", true)]
        public void IsRedirectFor_Table(string appRedirectUri, string link, bool expected)
        {
            Assert.AreEqual(expected, DeepLinkRedirectReceiver.IsRedirectFor(link, appRedirectUri));
        }

        [Test]
        public void StartReceiving_EmptyUri_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => receiver.StartReceiving(""));
            Assert.Throws<InvalidOperationException>(() => receiver.StartReceiving(null));
        }

        [Test]
        public void StartReceiving_RedirectUri_IsConfiguredUri()
        {
            using (IRedirectSession session = receiver.StartReceiving("i5:/"))
            {
                Assert.AreEqual("i5:/", session.RedirectUri);
            }
        }

        [Test]
        public void StartReceiving_SubscribesAndDisposeUnsubscribes()
        {
            IRedirectSession session = receiver.StartReceiving("i5:/");
            A.CallTo(application).Where(call => call.Method.Name == "add_DeepLinkActivated").MustHaveHappenedOnceExactly();

            session.Dispose();
            session.Dispose();

            A.CallTo(application).Where(call => call.Method.Name == "remove_DeepLinkActivated").MustHaveHappenedOnceExactly();
        }

        [Test]
        public void StartReceiving_AbsoluteUrlNeverRead()
        {
            using (IRedirectSession session = receiver.StartReceiving("i5:/"))
            {
                session.WaitForRedirectAsync(CancellationToken.None);
            }

            A.CallTo(() => application.AbsoluteURL).MustNotHaveHappened();
        }

        [Test]
        public async Task Wait_MatchingLink_CompletesWithDecodedParameters()
        {
            using (IRedirectSession session = receiver.StartReceiving("i5:/"))
            {
                Task<RedirectReceivedEventArgs> task = session.WaitForRedirectAsync(CancellationToken.None);

                RaiseLink("i5:/?code=4%2F0A&state=x+y");

                RedirectReceivedEventArgs args = await task;
                Assert.AreEqual("4/0A", args.RedirectParameters["code"]);
                Assert.AreEqual("x y", args.RedirectParameters["state"]);
                Assert.AreEqual("i5:/", args.RedirectUri);
            }
        }

        [Test]
        public async Task Wait_MatchingLinkWithFragment_FragmentNotPartOfLastValue()
        {
            using (IRedirectSession session = receiver.StartReceiving("i5:/"))
            {
                Task<RedirectReceivedEventArgs> task = session.WaitForRedirectAsync(CancellationToken.None);

                RaiseLink("i5:/?state=s&code=4%2F0A#_=_");

                RedirectReceivedEventArgs args = await task;
                Assert.AreEqual("4/0A", args.RedirectParameters["code"]);
                Assert.AreEqual("s", args.RedirectParameters["state"]);
            }
        }

        [Test]
        public async Task Wait_MatchingLinkWithoutQuery_CompletesWithEmptyParameters()
        {
            using (IRedirectSession session = receiver.StartReceiving("i5:/"))
            {
                Task<RedirectReceivedEventArgs> task = session.WaitForRedirectAsync(CancellationToken.None);

                RaiseLink("i5:/");

                RedirectReceivedEventArgs args = await task;
                Assert.AreEqual(0, args.RedirectParameters.Count);
            }
        }

        [Test]
        public async Task Wait_MatchingLink_UnsubscribesAfterwards()
        {
            IRedirectSession session = receiver.StartReceiving("i5:/");
            Task<RedirectReceivedEventArgs> task = session.WaitForRedirectAsync(CancellationToken.None);

            RaiseLink("i5:/?code=1");
            await task;

            A.CallTo(application).Where(call => call.Method.Name == "remove_DeepLinkActivated").MustHaveHappenedOnceExactly();
        }

        [Test]
        public void Wait_NonMatchingLink_KeepsWaiting()
        {
            using (IRedirectSession session = receiver.StartReceiving("i5:/"))
            {
                Task<RedirectReceivedEventArgs> task = session.WaitForRedirectAsync(CancellationToken.None);

                RaiseLink("other:/?code=1");
                RaiseLink("i5:/login?code=1");

                Assert.IsFalse(task.IsCompleted);
            }
        }

        [Test]
        public void Wait_MalformedLink_DoesNotThrowAndKeepsWaiting()
        {
            using (IRedirectSession session = receiver.StartReceiving("i5:/"))
            {
                Task<RedirectReceivedEventArgs> task = session.WaitForRedirectAsync(CancellationToken.None);

                Assert.DoesNotThrow(() => RaiseLink("::://%%%"));
                Assert.DoesNotThrow(() => RaiseLink(null));
                Assert.DoesNotThrow(() => RaiseLink(""));

                Assert.IsFalse(task.IsCompleted);
            }
        }

        [Test]
        public void Wait_LinkRaisedBeforeStartReceiving_NotProcessed()
        {
            RaiseLink("i5:/?code=old");

            using (IRedirectSession session = receiver.StartReceiving("i5:/"))
            {
                Task<RedirectReceivedEventArgs> task = session.WaitForRedirectAsync(CancellationToken.None);

                Assert.IsFalse(task.IsCompleted);
            }
        }

        [Test]
        public async Task Wait_LinkRaisedAfterDispose_NotProcessed()
        {
            IRedirectSession session = receiver.StartReceiving("i5:/");
            Task<RedirectReceivedEventArgs> task = session.WaitForRedirectAsync(CancellationToken.None);
            session.Dispose();

            RaiseLink("i5:/?code=1");

            await AssertCancelledAsync(task);
        }

        [Test]
        public async Task Wait_Cancelled_ThrowsOperationCanceledException()
        {
            using (IRedirectSession session = receiver.StartReceiving("i5:/"))
            {
                CancellationTokenSource cts = new CancellationTokenSource();
                Task<RedirectReceivedEventArgs> task = session.WaitForRedirectAsync(cts.Token);

                cts.Cancel();

                await AssertCancelledAsync(task);
            }
        }

        [Test]
        public void Wait_Twice_ThrowsInvalidOperationException()
        {
            using (IRedirectSession session = receiver.StartReceiving("i5:/"))
            {
                session.WaitForRedirectAsync(CancellationToken.None);
                Task<RedirectReceivedEventArgs> second = session.WaitForRedirectAsync(CancellationToken.None);

                Assert.IsTrue(second.IsFaulted);
                Assert.IsInstanceOf<InvalidOperationException>(second.Exception.InnerException);
            }
        }

        [Test]
        public void WarnIfStartedByRedirect_StartLinkMatches_LogsWarning()
        {
            A.CallTo(() => application.AbsoluteURL).Returns("i5:/?code=old");
            LogAssert.Expect(LogType.Warning, new Regex(@"started by a login redirect"));

            receiver.WarnIfStartedByRedirect("i5:/");
        }

        [Test]
        public void WarnIfStartedByRedirect_StartLinkDoesNotMatch_NoWarning()
        {
            A.CallTo(() => application.AbsoluteURL).Returns("other:/?code=old");

            receiver.WarnIfStartedByRedirect("i5:/");
            // an unexpected warning fails the test
        }

        [Test]
        public void WarnIfStartedByRedirect_NoStartLink_NoWarning()
        {
            A.CallTo(() => application.AbsoluteURL).Returns("");

            receiver.WarnIfStartedByRedirect("i5:/");
        }

        [Test]
        public void WarnIfStartedByRedirect_AbsoluteUrlThrows_DoesNotThrow()
        {
            A.CallTo(() => application.AbsoluteURL).Throws(new InvalidOperationException("boom"));

            Assert.DoesNotThrow(() => receiver.WarnIfStartedByRedirect("i5:/"));
        }
    }
}
