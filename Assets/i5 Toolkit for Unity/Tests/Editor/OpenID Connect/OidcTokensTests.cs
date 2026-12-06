using i5.Toolkit.Core.OpenIDConnectClient;
using NUnit.Framework;
using System;

namespace i5.Toolkit.Core.Tests.OpenIDConnectClient
{
    public class OidcTokensTests
    {
        private static readonly DateTime ReceivedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        [Test]
        public void FromAuthorizationAnswer_AllFieldsGiven_MapsAllFields()
        {
            AbstractAuthorizationFlowAnswer answer = new AbstractAuthorizationFlowAnswer()
            {
                access_token = "access",
                id_token = "id",
                refresh_token = "refresh",
                token_type = "Bearer"
            };

            OidcTokens tokens = OidcTokens.FromAuthorizationAnswer(answer, ReceivedAt);

            Assert.AreEqual("access", tokens.AccessToken);
            Assert.AreEqual("id", tokens.IdToken);
            Assert.AreEqual("refresh", tokens.RefreshToken);
            Assert.AreEqual("Bearer", tokens.TokenType);
        }

        [Test]
        public void FromAuthorizationAnswer_ExpiresInGiven_ExpiresAtIsReceivedTimePlusSeconds()
        {
            AbstractAuthorizationFlowAnswer answer = new AbstractAuthorizationFlowAnswer()
            {
                access_token = "access",
                expires_in = 3600
            };

            OidcTokens tokens = OidcTokens.FromAuthorizationAnswer(answer, ReceivedAt);

            Assert.IsTrue(tokens.ExpiresAt.HasValue);
            Assert.AreEqual(ReceivedAt.AddHours(1), tokens.ExpiresAt.Value);
            Assert.AreEqual(DateTimeKind.Utc, tokens.ExpiresAt.Value.Kind);
        }

        [Test]
        public void FromAuthorizationAnswer_ExpiresInZero_ExpiresAtNull()
        {
            AbstractAuthorizationFlowAnswer answer = new AbstractAuthorizationFlowAnswer()
            {
                access_token = "access",
                expires_in = 0
            };

            OidcTokens tokens = OidcTokens.FromAuthorizationAnswer(answer, ReceivedAt);

            Assert.IsNull(tokens.ExpiresAt);
        }

        [Test]
        public void FromAuthorizationAnswer_ScopeGiven_SplitsScopes()
        {
            AbstractAuthorizationFlowAnswer answer = new AbstractAuthorizationFlowAnswer()
            {
                access_token = "access",
                scope = "openid  profile email"
            };

            OidcTokens tokens = OidcTokens.FromAuthorizationAnswer(answer, ReceivedAt);

            CollectionAssert.AreEqual(new[] { "openid", "profile", "email" }, tokens.Scopes);
        }

        [Test]
        public void FromAuthorizationAnswer_ScopeEmpty_EmptyArray()
        {
            AbstractAuthorizationFlowAnswer answer = new AbstractAuthorizationFlowAnswer()
            {
                access_token = "access",
                scope = ""
            };

            OidcTokens tokens = OidcTokens.FromAuthorizationAnswer(answer, ReceivedAt);

            Assert.IsNotNull(tokens.Scopes);
            Assert.IsEmpty(tokens.Scopes);
        }

        [Test]
        public void FromAuthorizationAnswer_EmptyOptionalStrings_Null()
        {
            AbstractAuthorizationFlowAnswer answer = new AbstractAuthorizationFlowAnswer()
            {
                access_token = "access",
                id_token = "",
                refresh_token = "",
                token_type = ""
            };

            OidcTokens tokens = OidcTokens.FromAuthorizationAnswer(answer, ReceivedAt);

            Assert.IsNull(tokens.IdToken);
            Assert.IsNull(tokens.RefreshToken);
            Assert.IsNull(tokens.TokenType);
        }

        [Test]
        public void Constructor_EmptyAccessToken_Throws()
        {
            Assert.Throws<ArgumentException>(() => new OidcTokens(""));
            Assert.Throws<ArgumentException>(() => new OidcTokens(null));
        }

        [Test]
        public void Constructor_OnlyAccessToken_OptionalValuesEmpty()
        {
            OidcTokens tokens = new OidcTokens("access");

            Assert.AreEqual("access", tokens.AccessToken);
            Assert.IsNull(tokens.IdToken);
            Assert.IsNull(tokens.RefreshToken);
            Assert.IsNull(tokens.TokenType);
            Assert.IsNull(tokens.ExpiresAt);
            Assert.IsEmpty(tokens.Scopes);
        }

        [Test]
        public void FromAuthorizationAnswer_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => OidcTokens.FromAuthorizationAnswer(null, ReceivedAt));
        }
    }
}
