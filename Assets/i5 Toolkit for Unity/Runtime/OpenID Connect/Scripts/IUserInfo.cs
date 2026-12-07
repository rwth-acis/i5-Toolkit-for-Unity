using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace i5.Toolkit.Core.OpenIDConnectClient
{
    /// <summary>
    /// Contract specifying how user information that can be accessed from an OIDC provider 
    /// </summary>
    public interface IUserInfo
    {
        /// <summary>
        /// A human-readable handle of the logged in user that may be displayed in the UI.
        /// It is not guaranteed to be unique; use <see cref="Subject"/> to identify users
        /// </summary>
        string Username { get; }

        /// <summary>
        /// The real or display name of the logged in user
        /// </summary>
        string FullName { get; }

        /// <summary>
        /// The email address of the logged in user
        /// </summary>
        string Email { get; }

        /// <summary>
        /// Stable, unique and opaque identifier of the user at the provider.
        /// Use it to store or link users.
        /// Null if the implementation does not provide it
        /// </summary>
        string Subject => null;
    }
}