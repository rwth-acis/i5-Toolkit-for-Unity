using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace i5.Toolkit.Core.OpenIDConnectClient
{
    /// <summary>
    /// Description of the user information data for the Google client
    /// </summary>
    public class GoogleUserInfo : AbstractUserInfo
    {
        [SerializeField] private string given_name;
        [SerializeField] private string family_name;
        [SerializeField] private bool email_verified;
        [SerializeField] private string picture;

        /// <summary>
        /// The display name of the user (Google has no separate handle)
        /// This is a mapping based on the available user data of the OIDC provider
        /// </summary>
        public override string Username { get => name; }

        /// <summary>
        /// The given and family name of the user; falls back to the display name
        /// This is a mapping based on the available user data of the OIDC provider
        /// </summary>
        public override string FullName { get => FirstNonEmpty(CombineNames(given_name, family_name), name); }

        /// <summary>
        /// URL of the profile picture of the user
        /// </summary>
        public string Picture { get => NullIfEmpty(picture); }

        /// <summary>
        /// True if Google has verified the email address of the user
        /// </summary>
        public bool EmailVerified { get => email_verified; }

        /// <summary>
        /// Creates a new instance of the Google user info with the given parameters
        /// </summary>
        /// <param name="username">The user name of the user</param>
        /// <param name="email">The email address of the user</param>
        /// <param name="fullName">The full name of the user</param>
        public GoogleUserInfo(string username, string email, string fullName)
        {
            this.name = username;
            this.email = email;
            this.given_name = fullName;
        }
    }
}

