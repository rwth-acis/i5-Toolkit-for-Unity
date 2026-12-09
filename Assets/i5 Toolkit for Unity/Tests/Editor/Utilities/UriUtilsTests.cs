using i5.Toolkit.Core.Utilities;
using NUnit.Framework;
using System;
using System.Collections.Generic;

namespace i5.Toolkit.Core.Tests.Utilities
{
    /// <summary>
    /// Tests for the UriUtils class
    /// </summary>
    public class UriUtilsTests
    {
        /// <summary>
        /// Checks if GetUriParameters returns any empty dictionary if the given Uri does not contain parameters
        /// </summary>
        [Test]
        public void GetUriParameters_NoParameters_ReturnsEmptyDictionary()
        {
            Uri uri = new Uri("http://www.google.de");
            Dictionary<string, string> parameters = UriUtils.GetUriParameters(uri);

            Assert.NotNull(parameters);
            Assert.AreEqual(0, parameters.Count);
        }

        /// <summary>
        /// Checks that GetUriParameters returns the parameter if one is given in a Uri
        /// </summary>
        [Test]
        public void GetUriParameters_OneParameter_DictionaryContainsKeyValuePair()
        {
            Uri uri = new Uri("http://www.google.de?param=test");
            Dictionary<string, string> parameters = UriUtils.GetUriParameters(uri);

            Assert.IsTrue(parameters.ContainsKey("param"));
            string retrieved = parameters["param"];
            Assert.AreEqual("test", retrieved);
        }

        /// <summary>
        /// Checks that all parameters are returned if a Uri contains multiple parameters
        /// </summary>
        [Test]
        public void GetUriParameters_MultipleParameters_DictionaryContainsKeyValuePairs()
        {
            Uri uri = new Uri("http://www.google.de?param=test&number=1");
            Dictionary<string, string> parameters = UriUtils.GetUriParameters(uri);

            Assert.AreEqual(2, parameters.Count);

            Assert.IsTrue(parameters.ContainsKey("param"));
            string retrieved = parameters["param"];
            Assert.AreEqual("test", retrieved);
            Assert.IsTrue(parameters.ContainsKey("number"));
            retrieved = parameters["number"];
            Assert.AreEqual("1", retrieved);
        }

        /// <summary>
        /// Checks that only the first = splits key and value
        /// </summary>
        [Test]
        public void GetUriParameters_ValueContainsEquals_KeepsWholeValue()
        {
            Dictionary<string, string> parameters = UriUtils.GetUriParameters(new Uri("http://www.google.de?a=b=="));
            Assert.AreEqual("b==", parameters["a"]);
        }

        /// <summary>
        /// Checks that %xx sequences are decoded
        /// </summary>
        [Test]
        public void GetUriParameters_EncodedValue_IsDecoded()
        {
            Dictionary<string, string> parameters = UriUtils.GetUriParameters(new Uri("http://www.google.de?code=4%2F0A"));
            Assert.AreEqual("4/0A", parameters["code"]);
        }

        /// <summary>
        /// Checks that + is decoded to a space
        /// </summary>
        [Test]
        public void GetUriParameters_Plus_IsDecodedToSpace()
        {
            Dictionary<string, string> parameters = UriUtils.GetUriParameters(new Uri("http://www.google.de?a=hello+world"));
            Assert.AreEqual("hello world", parameters["a"]);
        }

        /// <summary>
        /// Checks that a parameter with an empty value is kept
        /// </summary>
        [Test]
        public void GetUriParameters_EmptyValue_KeptAsEmptyString()
        {
            Dictionary<string, string> parameters = UriUtils.GetUriParameters(new Uri("http://www.google.de?a="));
            Assert.AreEqual(1, parameters.Count);
            Assert.AreEqual("", parameters["a"]);
        }

        /// <summary>
        /// Checks that a key without = gets an empty value
        /// </summary>
        [Test]
        public void GetUriParameters_KeyWithoutEquals_EmptyValue()
        {
            Dictionary<string, string> parameters = UriUtils.GetUriParameters(new Uri("http://www.google.de?a&b=1"));
            Assert.AreEqual(2, parameters.Count);
            Assert.AreEqual("", parameters["a"]);
            Assert.AreEqual("1", parameters["b"]);
        }

        /// <summary>
        /// Checks that a second ? does not break parsing
        /// </summary>
        [Test]
        public void GetUriParameters_SecondQuestionMarkInValue_KeptInValue()
        {
            Dictionary<string, string> parameters = UriUtils.GetUriParameters(new Uri("http://www.google.de?a=b?c"));
            Assert.AreEqual("b?c", parameters["a"]);
        }

        /// <summary>
        /// Checks that the fragment is not part of the query parameters
        /// </summary>
        [Test]
        public void GetUriParameters_FragmentAfterQuery_IsIgnored()
        {
            Dictionary<string, string> parameters = UriUtils.GetUriParameters(new Uri("http://www.google.de?a=1#frag=2"));
            Assert.AreEqual(1, parameters.Count);
            Assert.AreEqual("1", parameters["a"]);
        }

        /// <summary>
        /// Checks that empty segments are skipped
        /// </summary>
        [Test]
        public void GetUriParameters_EmptySegments_AreSkipped()
        {
            Dictionary<string, string> parameters = UriUtils.GetUriParameters(new Uri("http://www.google.de?a=1&&b=2&"));
            Assert.AreEqual(2, parameters.Count);
        }

        /// <summary>
        /// Checks that the first occurrence of a duplicate key wins
        /// </summary>
        [Test]
        public void GetUriParameters_DuplicateKey_FirstWins()
        {
            Dictionary<string, string> parameters = UriUtils.GetUriParameters(new Uri("http://www.google.de?a=1&a=2"));
            Assert.AreEqual(1, parameters.Count);
            Assert.AreEqual("1", parameters["a"]);
        }

        /// <summary>
        /// Checks parsing for a custom scheme uri
        /// </summary>
        [Test]
        public void GetUriParameters_CustomSchemeWithPath_ParsesParameters()
        {
            Dictionary<string, string> parameters = UriUtils.GetUriParameters(new Uri("i5:/?code=x&state=y"));
            Assert.AreEqual("x", parameters["code"]);
            Assert.AreEqual("y", parameters["state"]);
        }

        /// <summary>
        /// Checks parsing for a custom scheme uri with a host
        /// </summary>
        [Test]
        public void GetUriParameters_CustomSchemeWithHost_ParsesParameters()
        {
            Dictionary<string, string> parameters = UriUtils.GetUriParameters(new Uri("i5://login?code=x"));
            Assert.AreEqual("x", parameters["code"]);
        }

        /// <summary>
        /// Checks that fragment parameters are parsed
        /// </summary>
        [Test]
        public void GetUriFragments_Fragment_ParsesParameters()
        {
            Dictionary<string, string> fragments = UriUtils.GetUriFragments(new Uri("http://www.google.de/cb#access_token=x&state=y"));
            Assert.AreEqual(2, fragments.Count);
            Assert.AreEqual("x", fragments["access_token"]);
            Assert.AreEqual("y", fragments["state"]);
        }

        /// <summary>
        /// Checks that a missing fragment gives an empty dictionary
        /// </summary>
        [Test]
        public void GetUriFragments_NoFragment_ReturnsEmptyDictionary()
        {
            Dictionary<string, string> fragments = UriUtils.GetUriFragments(new Uri("http://www.google.de?a=1"));
            Assert.NotNull(fragments);
            Assert.AreEqual(0, fragments.Count);
        }

        /// <summary>
        /// Checks that a leading ? is accepted
        /// </summary>
        [Test]
        public void ParseQueryString_WithLeadingQuestionMark_ParsesParameters()
        {
            Dictionary<string, string> parameters = UriUtils.ParseQueryString("?a=1&b=2");
            Assert.AreEqual(2, parameters.Count);
            Assert.AreEqual("1", parameters["a"]);
        }

        /// <summary>
        /// Checks that the leading ? is optional
        /// </summary>
        [Test]
        public void ParseQueryString_WithoutLeadingQuestionMark_ParsesParameters()
        {
            Dictionary<string, string> parameters = UriUtils.ParseQueryString("a=1&b=2");
            Assert.AreEqual(2, parameters.Count);
            Assert.AreEqual("2", parameters["b"]);
        }

        /// <summary>
        /// Checks that null and empty input give an empty dictionary
        /// </summary>
        [Test]
        public void ParseQueryString_NullOrEmpty_ReturnsEmptyDictionary()
        {
            Assert.AreEqual(0, UriUtils.ParseQueryString(null).Count);
            Assert.AreEqual(0, UriUtils.ParseQueryString("").Count);
        }

        [Test]
        public void WordArrayToSpaceEscapedString_EmptyArray_EmptyString()
        {
            string[] array = new string[0];
            string result = UriUtils.WordArrayToSpaceEscapedString(array);
            Assert.AreEqual("", result);
        }

        [Test]
        public void WordArrayToSpaceEscapedString_OneWord_CreatesString()
        {
            string[] array = new string[] { "hello" };
            string result = UriUtils.WordArrayToSpaceEscapedString(array);
            Assert.AreEqual("hello", result);
        }

        [Test]
        public void WordArrayToSpaceEscapedString_MultipleWords_CreatesString()
        {
            string[] array = new string[] { "hello", "world" };
            string result = UriUtils.WordArrayToSpaceEscapedString(array);
            Assert.AreEqual("hello%20world", result);
        }

        [Test]
        public void DictionaryToParameterString_EmptyDictionary_EmptyString()
        {
            Dictionary<string, string> dict = new Dictionary<string, string>();
            string result = UriUtils.DictionaryToParameterString(dict);
            Assert.AreEqual("", result);
        }

        [Test]
        public void DictionaryToParameterString_OneEntry_ReturnsKeyValue()
        {
            Dictionary<string, string> dict = new Dictionary<string, string>();
            dict.Add("hello", "world");
            string result = UriUtils.DictionaryToParameterString(dict);
            Assert.AreEqual("hello=world", result);
        }

        [Test]
        public void DictionaryToParameterString_MultipleEntries_SplitByAnd()
        {
            Dictionary<string, int> dict = new Dictionary<string, int>();
            dict.Add("one", 1);
            dict.Add("two", 2);
            string result = UriUtils.DictionaryToParameterString(dict);
            Assert.AreEqual("one=1&two=2", result);
        }
    }
}
