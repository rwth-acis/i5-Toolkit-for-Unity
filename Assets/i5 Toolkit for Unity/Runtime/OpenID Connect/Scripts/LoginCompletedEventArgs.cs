using System;

namespace i5.Toolkit.Core.OpenIDConnectClient
{
    /// <summary>
    /// Event arguments of the event that is raised when a login was completed
    /// </summary>
    public class LoginCompletedEventArgs : EventArgs
    {
        /// <summary>
        /// The tokens that were received during the login
        /// </summary>
        public OidcTokens Tokens { get; }

        /// <summary>
        /// Creates new event arguments
        /// </summary>
        /// <param name="tokens">The tokens that were received during the login</param>
        public LoginCompletedEventArgs(OidcTokens tokens)
        {
            Tokens = tokens;
        }
    }
}
