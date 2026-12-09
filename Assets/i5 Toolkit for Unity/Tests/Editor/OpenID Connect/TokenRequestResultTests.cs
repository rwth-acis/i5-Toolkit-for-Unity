using i5.Toolkit.Core.OpenIDConnectClient;
using NUnit.Framework;
using System;

namespace i5.Toolkit.Core.Tests.OpenIDConnectClient
{
    public class TokenRequestResultTests
    {
        [Test]
        public void Succeeded_AnswerGiven_SuccessWithAnswer()
        {
            AbstractAuthorizationFlowAnswer answer = new AbstractAuthorizationFlowAnswer() { access_token = "myAccessToken" };

            TokenRequestResult result = TokenRequestResult.Succeeded(answer);

            Assert.IsTrue(result.Success);
            Assert.AreSame(answer, result.Answer);
            Assert.AreEqual(TokenRequestErrorKind.None, result.ErrorKind);
            Assert.IsNull(result.Error);
            Assert.IsNull(result.ErrorDescription);
        }

        [Test]
        public void Succeeded_AnswerNull_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => TokenRequestResult.Succeeded(null));
        }

        [Test]
        public void Failed_AllValuesGiven_AllFieldsSet()
        {
            TokenRequestResult result = TokenRequestResult.Failed(TokenRequestErrorKind.ProviderError,
                "my message", 400, "invalid_grant", "Code not valid");

            Assert.IsFalse(result.Success);
            Assert.IsNull(result.Answer);
            Assert.AreEqual(TokenRequestErrorKind.ProviderError, result.ErrorKind);
            Assert.AreEqual("my message", result.Message);
            Assert.AreEqual(400, result.StatusCode);
            Assert.AreEqual("invalid_grant", result.Error);
            Assert.AreEqual("Code not valid", result.ErrorDescription);
        }

        [Test]
        public void Failed_OnlyKindAndMessage_DefaultsForOtherFields()
        {
            TokenRequestResult result = TokenRequestResult.Failed(TokenRequestErrorKind.NetworkError, "offline");

            Assert.AreEqual(0, result.StatusCode);
            Assert.IsNull(result.Error);
            Assert.IsNull(result.ErrorDescription);
        }

        [Test]
        public void ToString_ReturnsMessage()
        {
            TokenRequestResult result = TokenRequestResult.Failed(TokenRequestErrorKind.HttpError, "my message");

            Assert.AreEqual("my message", result.ToString());
        }
    }
}
