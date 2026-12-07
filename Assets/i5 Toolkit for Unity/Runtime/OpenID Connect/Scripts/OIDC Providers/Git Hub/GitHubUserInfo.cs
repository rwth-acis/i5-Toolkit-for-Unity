using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace i5.Toolkit.Core.OpenIDConnectClient
{
    /// <summary>
    /// Description of the user information data for the Git Hub client
    /// </summary>
    public class GitHubUserInfo : AbstractUserInfo
    {
        [SerializeField] private string login;
        [SerializeField] private long id;

        /// <summary>
        /// The login name (handle) of the user
        /// </summary>
        public override string Username { get => login; }

        /// <summary>
        /// The profile name of the user; falls back to the login name if the profile has no name
        /// </summary>
        public override string FullName { get => FirstNonEmpty(name, login); }

        /// <summary>
        /// The numeric GitHub user ID as a string
        /// </summary>
        public override string Subject { get => id != 0 ? id.ToString(CultureInfo.InvariantCulture) : null; }

        /// <summary>
        /// Creates a new instance of the GitHub user info with the given parameters
        /// </summary>
        /// <param name="loginName">The user name of the user</param>
        /// <param name="email">The email address of the user</param>
        public GitHubUserInfo(string loginName, string email)
        {
            this.login = loginName;
            this.email = email;
        }
    }
}
