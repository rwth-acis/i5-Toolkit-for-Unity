using System;
using System.Collections.Generic;

namespace i5.Toolkit.Core.Utilities
{
    /// <summary>
    /// Utility functions for operating on Uris
    /// </summary>
    public class UriUtils
    {
        /// <summary>
        /// Rewrites a given URI that points to a file so that it points to the location specified by the relative file path
        /// The relative file path starts at the uri's destination
        /// </summary>
        /// <param name="uri">The uri which should be rewritten</param>
        /// <param name="relativeFilePath">A relative file path starting at uri's location</param>
        /// <returns>Returns an absolute Uri which points to the location of the relative file path</returns>
        public static string RewriteFileUriPath(Uri uri, string relativeFilePath)
        {
            // construct the uri by first collecting the authority part of the uri
            string resultUri = uri.GetLeftPart(UriPartial.Authority);
            // add all segments except of the last one which is the file name
            for (int i = 0; i < uri.Segments.Length - 1; i++)
            {
                resultUri += uri.Segments[i];
            }
            resultUri += relativeFilePath;
            // after the file path, add any arguments that were specified
            resultUri += uri.Query;
            return resultUri;
        }

        /// <summary>
        /// Extracts the fragment parameters of a given uri (the part after the first '#') and returns them
        /// </summary>
        /// <param name="uri">The uri which contains the fragment</param>
        /// <returns>Returns the decoded fragment parameters of the uri; never null</returns>
        public static Dictionary<string, string> GetUriFragments(Uri uri)
        {
            return GetUriParams(uri, '#');
        }

        /// <summary>
        /// Extracts the parameters of a given uri and returns them
        /// </summary>
        /// <param name="uri">The uri which contains the parameters</param>
        /// <returns>Returns the decoded parameters of the uri; never null</returns>
        public static Dictionary<string, string> GetUriParameters(Uri uri)
        {
            return GetUriParams(uri, '?');
        }

        /// <summary>
        /// Parses a query string of the form key=value&amp;key2=value2 into a dictionary.
        /// Keys and values are split at the first '=', %xx sequences and '+' are decoded,
        /// empty values are kept, empty segments are skipped and the first occurrence of a duplicate key wins.
        /// </summary>
        /// <param name="query">The query string; a leading '?' or '#' is optional</param>
        /// <returns>Returns the decoded parameters; never null</returns>
        public static Dictionary<string, string> ParseQueryString(string query)
        {
            Dictionary<string, string> parameters = new Dictionary<string, string>();
            if (string.IsNullOrEmpty(query))
            {
                return parameters;
            }

            if (query[0] == '?' || query[0] == '#')
            {
                query = query.Substring(1);
            }

            string[] segments = query.Split('&');
            for (int i = 0; i < segments.Length; i++)
            {
                string segment = segments[i];
                if (segment.Length == 0)
                {
                    continue;
                }

                string key;
                string value;
                int equalsIndex = segment.IndexOf('=');
                if (equalsIndex < 0)
                {
                    key = segment;
                    value = "";
                }
                else
                {
                    key = segment.Substring(0, equalsIndex);
                    value = segment.Substring(equalsIndex + 1);
                }

                key = DecodeComponent(key);
                value = DecodeComponent(value);
                if (!parameters.ContainsKey(key))
                {
                    parameters.Add(key, value);
                }
            }

            return parameters;
        }

        private static string DecodeComponent(string component)
        {
            // malformed % sequences are kept as they are by UnescapeDataString
            return Uri.UnescapeDataString(component.Replace('+', ' '));
        }

        private static Dictionary<string, string> GetUriParams(Uri uri, char separator)
        {
            string uriString = uri.OriginalString;
            int start = uriString.IndexOf(separator);
            if (start < 0)
            {
                return new Dictionary<string, string>();
            }

            string part = uriString.Substring(start + 1);
            if (separator == '?')
            {
                // the query ends at the fragment
                int fragmentStart = part.IndexOf('#');
                if (fragmentStart >= 0)
                {
                    part = part.Substring(0, fragmentStart);
                }
            }

            return ParseQueryString(part);
        }

        public static string WordArrayToSpaceEscapedString(string[] array)
        {
            string concatArray = "";
            for (int i = 0; i < array.Length; i++)
            {
                concatArray += array[i];
                if (i < array.Length - 1)
                {
                    concatArray += "%20";
                }
            }
            return concatArray;
        }

        public static string DictionaryToParameterString<T>(Dictionary<string, T> dictionary)
        {
            string parameters = "";
            foreach(KeyValuePair<string, T> entry in dictionary)
            {
                parameters += entry.Key + "=" + entry.Value.ToString() + "&";
            }
            // remove the last &
            if (parameters.Length > 0)
            {
                parameters = parameters.Substring(0, parameters.Length - 1);
            }
            // escape spaces
            parameters.Replace(" ", "%20");
            return parameters;
        }
    }
}