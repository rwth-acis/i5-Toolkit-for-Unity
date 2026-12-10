using i5.Toolkit.Core.Utilities;
using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace i5.Toolkit.Core.OpenIDConnectClient
{
    /// <summary>
    /// Receives the redirect with a local web server on the loopback address.
    /// Used in the Editor and in standalone apps.
    /// </summary>
    public class LoopbackRedirectReceiver : IRedirectReceiver
    {
        /// <summary>
        /// Optional fixed URI on which the server listens, e.g. http://127.0.0.1:52229/ .
        /// If it is null or empty, a free port is chosen for every session.
        /// The value is never changed by the receiver.
        /// </summary>
        public string ListeningUri { get; set; }

        /// <summary>
        /// Optional HTML page that is sent to the browser after the redirect.
        /// If it is null or empty, a default page is built which forwards to the app's redirect URI (if there is one).
        /// </summary>
        public string ResponseString { get; set; }

        /// <summary>
        /// Starts the web server. The listener is started synchronously, so this method throws
        /// if it cannot be started (e.g. because the port is in use or access to the URI is denied).
        /// </summary>
        /// <param name="appRedirectUri">Optional URI to which the default response page forwards the browser</param>
        /// <returns>Returns the session that waits for the redirect</returns>
        public IRedirectSession StartReceiving(string appRedirectUri)
        {
            string redirectUri = string.IsNullOrEmpty(ListeningUri) ? GenerateListeningUri() : ListeningUri;

            // the listener requires a trailing slash; the redirect URI stays exactly as it was configured
            string prefix = redirectUri.EndsWith("/") ? redirectUri : redirectUri + "/";

            HttpListener listener = new HttpListener();
            try
            {
                listener.Prefixes.Add(prefix);
                listener.Start();
            }
            catch (Exception)
            {
                try
                {
                    listener.Close();
                }
                catch (Exception)
                {
                    // the listener is discarded anyway
                }
                throw;
            }

            i5Debug.Log("OIDC redirect receiver now listening on address " + redirectUri, this);
            return new LoopbackRedirectSession(listener, redirectUri, prefix, BuildResponsePage(appRedirectUri));
        }

        private string BuildResponsePage(string appRedirectUri)
        {
            if (!string.IsNullOrEmpty(ResponseString))
            {
                return ResponseString;
            }
            string refresh = "";
            if (!string.IsNullOrEmpty(appRedirectUri))
            {
                refresh = "<meta http-equiv=\"Refresh\" content=\"0; url = "
                    + WebUtility.HtmlEncode(appRedirectUri) + "\" />";
            }
            return "<html><head>" + refresh + "</head><body>Please return to the app</body></html>";
        }

        /// <summary>
        /// Creates a loopback URI with a free port
        /// </summary>
        /// <returns>Returns the URI</returns>
        private static string GenerateListeningUri()
        {
            return "http://" + IPAddress.Loopback + ":" + GetUnusedPort() + "/";
        }

        private static int GetUnusedPort()
        {
            TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }

        private class LoopbackRedirectSession : IRedirectSession
        {
            private readonly HttpListener listener;
            private readonly string listeningPath;
            private readonly string responsePage;
            private int disposed;
            private int waiting;

            public string RedirectUri { get; }

            public LoopbackRedirectSession(HttpListener listener, string redirectUri, string prefix, string responsePage)
            {
                this.listener = listener;
                RedirectUri = redirectUri;
                this.responsePage = responsePage;
                listeningPath = new Uri(prefix).AbsolutePath;
            }

            public async Task<RedirectReceivedEventArgs> WaitForRedirectAsync(CancellationToken cancellationToken)
            {
                if (Interlocked.Exchange(ref waiting, 1) == 1)
                {
                    throw new InvalidOperationException("The session is already waiting for a redirect or has already received it.");
                }

                using (cancellationToken.Register(Dispose))
                {
                    try
                    {
                        while (true)
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                            HttpListenerContext context = await listener.GetContextAsync().ConfigureAwait(false);

                            if (!IsPathOfRedirect(context.Request.Url))
                            {
                                // e.g. the browser asks for /favicon.ico: not the redirect, keep waiting
                                context.Response.StatusCode = 404;
                                context.Response.Close();
                                continue;
                            }

                            byte[] buffer = Encoding.UTF8.GetBytes(responsePage);
                            context.Response.ContentType = "text/html; charset=utf-8";
                            context.Response.ContentLength64 = buffer.Length;
                            context.Response.OutputStream.Write(buffer, 0, buffer.Length);
                            context.Response.OutputStream.Close();

                            RedirectReceivedEventArgs args = new RedirectReceivedEventArgs(
                                context.Request.QueryString.ToDictionary(), RedirectUri);
                            // one redirect is enough
                            Dispose();
                            return args;
                        }
                    }
                    catch (Exception) when (cancellationToken.IsCancellationRequested || Volatile.Read(ref disposed) == 1)
                    {
                        // closing the listener unblocks GetContextAsync with an ObjectDisposedException or HttpListenerException
                        throw new OperationCanceledException(cancellationToken);
                    }
                }
            }

            private bool IsPathOfRedirect(Uri requestUrl)
            {
                string path = requestUrl.AbsolutePath;
                return string.Equals(path, listeningPath, StringComparison.Ordinal)
                    || string.Equals(path.TrimEnd('/'), listeningPath.TrimEnd('/'), StringComparison.Ordinal);
            }

            public void Dispose()
            {
                if (Interlocked.Exchange(ref disposed, 1) == 1)
                {
                    return;
                }
                try
                {
                    listener.Close();
                }
                catch (Exception)
                {
                    // never throws
                }
            }
        }
    }
}
