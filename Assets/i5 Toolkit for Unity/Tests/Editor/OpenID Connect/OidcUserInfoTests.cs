using i5.Toolkit.Core.OpenIDConnectClient;
using i5.Toolkit.Core.Utilities;
using NUnit.Framework;

namespace i5.Toolkit.Core.Tests.OpenIDConnectClient
{
    /// <summary>
    /// Tests that parse realistic provider JSON into the user info classes
    /// </summary>
    public class OidcUserInfoTests
    {
        private const string GitHubJson = "{\"login\":\"octocat\",\"id\":583231,\"name\":\"The Octocat\",\"email\":\"octo@github.com\"}";
        private const string GitHubNoNameJson = "{\"login\":\"octocat\",\"id\":583231,\"name\":null,\"email\":null}";
        private const string GoogleJson = "{\"sub\":\"110169\",\"name\":\"Jane Doe (Display)\",\"given_name\":\"Jane\",\"family_name\":\"Doe\",\"picture\":\"https://x/p.jpg\",\"email\":\"jane@x.org\",\"email_verified\":true}";
        private const string GoogleNoFamilyJson = "{\"sub\":\"110169\",\"name\":\"Jane D\",\"given_name\":\"Jane\"}";
        private const string GoogleNoPartsJson = "{\"sub\":\"110169\",\"name\":\"Jane D\"}";
        private const string KeycloakJson = "{\"sub\":\"kc-1\",\"preferred_username\":\"jdoe\",\"name\":\"Jane Doe\",\"given_name\":\"Jane\",\"family_name\":\"Doe\",\"email\":\"jane@x.org\",\"email_verified\":true}";
        private const string KeycloakNoUsernameJson = "{\"sub\":\"kc-1\",\"name\":\"Jane Doe\"}";
        private const string OidcJson = "{\"sub\":\"s-1\",\"name\":\"Jane Doe\",\"email\":\"jane@x.org\"}";

        private static T Parse<T>(string json)
        {
            return new JsonUtilityAdapter().FromJson<T>(json);
        }

        private class MinimalUserInfo : IUserInfo
        {
            public string Username => "u";
            public string FullName => "f";
            public string Email => "e";
        }

        [Test]
        public void GitHub_RealJson_MapsFields()
        {
            GitHubUserInfo info = Parse<GitHubUserInfo>(GitHubJson);

            Assert.AreEqual("octocat", info.Username);
            Assert.AreEqual("The Octocat", info.FullName);
            Assert.AreEqual("583231", info.Subject);
            Assert.AreEqual("octo@github.com", info.Email);
        }

        [Test]
        public void GitHub_NameNull_FullNameFallsBackToLogin()
        {
            GitHubUserInfo info = Parse<GitHubUserInfo>(GitHubNoNameJson);

            Assert.AreEqual("octocat", info.Username);
            Assert.AreEqual("octocat", info.FullName);
            Assert.AreEqual("583231", info.Subject);
        }

        [Test]
        public void Google_RealJson_MapsFields()
        {
            GoogleUserInfo info = Parse<GoogleUserInfo>(GoogleJson);

            Assert.AreEqual("Jane Doe (Display)", info.Username);
            Assert.AreEqual("Jane Doe", info.FullName);
            Assert.AreEqual("110169", info.Subject);
            Assert.AreEqual("https://x/p.jpg", info.Picture);
            Assert.IsTrue(info.EmailVerified);
            Assert.AreEqual("jane@x.org", info.Email);
        }

        [Test]
        public void Google_NoFamilyName_FullNameHasNoTrailingSpace()
        {
            GoogleUserInfo info = Parse<GoogleUserInfo>(GoogleNoFamilyJson);

            Assert.AreEqual("Jane D", info.Username);
            Assert.AreEqual("Jane", info.FullName);
            Assert.AreEqual("110169", info.Subject);
        }

        [Test]
        public void Google_NoGivenAndFamilyName_FullNameFallsBackToName()
        {
            GoogleUserInfo info = Parse<GoogleUserInfo>(GoogleNoPartsJson);

            Assert.AreEqual("Jane D", info.Username);
            Assert.AreEqual("Jane D", info.FullName);
            Assert.AreEqual("110169", info.Subject);
        }

        [Test]
        public void LearningLayers_RealJson_MapsFields()
        {
            LearningLayersUserInfo info = Parse<LearningLayersUserInfo>(KeycloakJson);

            Assert.AreEqual("jdoe", info.Username);
            Assert.AreEqual("Jane Doe", info.FullName);
            Assert.AreEqual("kc-1", info.Subject);
            Assert.AreEqual("jane@x.org", info.Email);
            Assert.IsTrue(info.EmailVerified);
        }

        [Test]
        public void LearningLayers_NoPreferredUsername_UsernameFallsBackToName()
        {
            LearningLayersUserInfo info = Parse<LearningLayersUserInfo>(KeycloakNoUsernameJson);

            Assert.AreEqual("Jane Doe", info.Username);
            Assert.AreEqual("Jane Doe", info.FullName);
            Assert.AreEqual("kc-1", info.Subject);
        }

        [Test]
        public void AbstractUserInfo_RealJson_MapsFields()
        {
            AbstractUserInfo info = Parse<AbstractUserInfo>(OidcJson);

            Assert.AreEqual("Jane Doe", info.Username);
            Assert.AreEqual("Jane Doe", info.FullName);
            Assert.AreEqual("s-1", info.Subject);
            Assert.AreEqual("jane@x.org", info.Email);
        }

        [Test]
        public void AbstractUserInfo_NoSub_SubjectIsNull()
        {
            Assert.IsNull(Parse<AbstractUserInfo>("{\"name\":\"x\"}").Subject);
        }

        [Test]
        public void IUserInfo_ImplementationWithoutSubject_SubjectIsNull()
        {
            IUserInfo info = new MinimalUserInfo();

            Assert.IsNull(info.Subject);
        }

        [Test]
        public void Constructors_ValuesGiven_GettersReturnThem()
        {
            Assert.AreEqual("tester", new GitHubUserInfo("tester", "t@x").Username);

            GoogleUserInfo google = new GoogleUserInfo("u", "e", "Full");
            Assert.AreEqual("u", google.Username);
            Assert.AreEqual("Full", google.FullName);

            Assert.AreEqual("Tester", new LearningLayersUserInfo("u", "e", "Tester").FullName);
        }
    }
}
