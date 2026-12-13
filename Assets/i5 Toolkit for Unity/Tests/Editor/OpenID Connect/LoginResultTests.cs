using i5.Toolkit.Core.OpenIDConnectClient;
using NUnit.Framework;
using System;

namespace i5.Toolkit.Core.Tests.OpenIDConnectClient
{
    public class LoginResultTests
    {
        [Test]
        public void Succeeded_TokensGiven_SuccessWithTokens()
        {
            OidcTokens tokens = new OidcTokens("abc");

            LoginResult result = LoginResult.Succeeded(tokens);

            Assert.IsTrue(result.Success);
            Assert.AreSame(tokens, result.Tokens);
            Assert.IsNull(result.Failure);
        }

        [Test]
        public void Succeeded_Null_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => LoginResult.Succeeded(null));
        }

        [Test]
        public void Failed_FailureGiven_NoSuccessWithFailure()
        {
            LoginFailedEventArgs failure = new LoginFailedEventArgs(LoginFailureReason.Timeout, "too slow");

            LoginResult result = LoginResult.Failed(failure);

            Assert.IsFalse(result.Success);
            Assert.AreSame(failure, result.Failure);
            Assert.IsNull(result.Tokens);
        }

        [Test]
        public void Failed_Null_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => LoginResult.Failed(null));
        }

        [Test]
        public void ToString_Failure_ReturnsMessage()
        {
            LoginResult result = LoginResult.Failed(new LoginFailedEventArgs(LoginFailureReason.Timeout, "too slow"));

            Assert.AreEqual("too slow", result.ToString());
        }
    }
}
