using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace i5.Toolkit.Core.OpenIDConnectClient
{
    /// <summary>
    /// Description of the user information data for the client
    /// </summary>
    public class AbstractUserInfo : IUserInfo
    {
        [SerializeField] protected string name;
        [SerializeField] protected string email;
        [SerializeField] protected string sub;

        /// <summary>
        /// The username of the user
        /// This is a mapping based on the available user data of the OIDC provider
        /// </summary>
        public virtual string Username { get => name; }

        /// <summary>
        /// The email address of the user
        /// This is a mapping based on the available user data of the OIDC provider
        /// </summary>
        public virtual string Email { get => email; }

        /// <summary>
        /// A clear name of the user
        /// This is a mapping based on the available user data of the OIDC provider
        /// </summary>
        public virtual string FullName { get => name; }

        /// <summary>
        /// Stable, unique and opaque identifier of the user at the provider
        /// This is a mapping based on the available user data of the OIDC provider
        /// </summary>
        public virtual string Subject { get => NullIfEmpty(sub); }

        /// <summary>
        /// Returns the first value that is not null, empty or whitespace
        /// </summary>
        /// <param name="values">The candidates in order of priority</param>
        /// <returns>The first usable value or null if there is none</returns>
        protected static string FirstNonEmpty(params string[] values)
        {
            foreach (string value in values)
            {
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value;
                }
            }
            return null;
        }

        /// <summary>
        /// Joins a given name and a family name with a single space
        /// </summary>
        /// <param name="givenName">The given name; can be null or empty</param>
        /// <param name="familyName">The family name; can be null or empty</param>
        /// <returns>The combined name or null if both parts are empty</returns>
        protected static string CombineNames(string givenName, string familyName)
        {
            string combined = ((givenName ?? "").Trim() + " " + (familyName ?? "").Trim()).Trim();
            return combined.Length == 0 ? null : combined;
        }

        /// <summary>
        /// Converts empty or whitespace strings to null
        /// </summary>
        /// <param name="value">The string to check</param>
        /// <returns>The string or null if it is null, empty or whitespace</returns>
        protected static string NullIfEmpty(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }
    }
}
