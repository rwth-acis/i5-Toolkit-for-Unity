using i5.Toolkit.Core.Utilities;
using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace i5.Toolkit.Core.OpenIDConnectClient
{
    /// <summary>
    /// Implementation of a server that serves the redirect after the OpenID Connect login
    /// </summary>
    public class RedirectServerListener : IRedirectServerListener
    {
        // guards http and serverActive which are accessed by the caller's thread and the listener thread
        private readonly object serverLock = new object();
        private HttpListener http;
        private volatile bool serverActive;

        /// <summary>
        /// Event which is raised once a redirect is received
        /// </summary>
        public event EventHandler<RedirectReceivedEventArgs> RedirectReceived;

        /// <summary>
        /// True if the server is active
        /// </summary>
        public bool ServerActive => serverActive;

        /// <summary>
        /// The URI whrere the server listens for the redirect
        /// </summary>
        public string ListeningUri { get; set; }

        /// <summary>
        /// HTML response that is given on the redirect request
        /// </summary>
        public string ResponseString { get; set; }

        /// <summary>
        /// Creates a new instance of the RedirectServerListener
        /// </summary>
        public RedirectServerListener()
        {
            ResponseString = "<html><head></head><body>Please return to the app</body></html>";
        }

        /// <summary>
        /// Starts the server
        /// The listener is started synchronously, so this method throws if it cannot be started
        /// (e.g. because the port is already in use or access to the URI is denied).
        /// In this case, <see cref="ServerActive"/> stays false and the server can be started again later.
        /// </summary>
        public void StartServer()
        {
            lock (serverLock)
            {
                if (serverActive)
                {
                    i5Debug.LogWarning("Server is already running. There is no need to start it at the moment.", this);
                    return;
                }

                if (string.IsNullOrEmpty(ListeningUri))
                {
                    ListeningUri = GenerateListeningUri();
                }
                // some services require the IP address and port without a trailing slash
                // however, the server requires it to start
                // ListeningUri stays unchanged so that the login request, the redirect event and the token request
                // all use exactly the URI that was configured
                string origListeningUri = ListeningUri;
                string prefix = ListeningUri;
                if (!prefix.EndsWith("/"))
                {
                    i5Debug.Log(
                        "Server's listening URI needs to end with a slash. " +
                        "I will automatically append this slash for the listener.", this);
                    prefix += "/";
                }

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
                    http = null;
                    serverActive = false;
                    throw;
                }

                http = listener;
                serverActive = true;

                // the thread only waits for the request; it must not keep the process alive
                Thread serverThread = new Thread(() => Listen(listener, origListeningUri))
                {
                    IsBackground = true,
                    Name = "i5 OIDC redirect listener"
                };
                serverThread.Start();
            }
            i5Debug.Log("OIDC Redirect server now listening on address " + ListeningUri, this);
        }

        /// <summary>
        /// Stops the server immediately and aborts the current operation
        /// </summary>
        public void StopServerImmediately()
        {
            HttpListener listener;
            lock (serverLock)
            {
                if (!serverActive)
                {
                    i5Debug.LogWarning("Server is already stopped. There is no need to stop it at the moment.", this);
                    return;
                }
                serverActive = false;
                listener = http;
                http = null;
            }

            // closing the listener unblocks the thread that waits for a request; it then exits on its own
            CloseListener(listener);
            i5Debug.Log("HTTPListener stopped.", this);
        }

        /// <summary>
        /// Listens for requests
        /// This method is executed on a separate thread
        /// </summary>
        /// <param name="listener">The listener that was started by StartServer</param>
        /// <param name="redirectUri">The URI that is reported to the receivers of the redirect event</param>
        private void Listen(HttpListener listener, string redirectUri)
        {
            RedirectReceivedEventArgs receivedArgs = null;
            try
            {
                while (IsCurrentListener(listener))
                {
                    HttpListenerContext context = listener.GetContext();

                    byte[] buffer = System.Text.Encoding.UTF8.GetBytes(ResponseString);
                    context.Response.ContentLength64 = buffer.Length;
                    var responseOutput = context.Response.OutputStream;
                    responseOutput.Write(buffer, 0, buffer.Length);
                    responseOutput.Close();

                    receivedArgs = new RedirectReceivedEventArgs(context.Request.QueryString.ToDictionary(), redirectUri);
                    // one redirect is enough: shut the server down
                    break;
                }
            }
            catch (Exception) when (!IsCurrentListener(listener))
            {
                // the server was stopped on purpose, which unblocks GetContext with an exception
            }
            catch (Exception e)
            {
                i5Debug.LogError("OIDC server encountered an error: " + e.ToString() + "\nShutting server down.", this);
            }
            finally
            {
                // leave the server in a consistent state whatever happened: not active, listener closed
                lock (serverLock)
                {
                    if (ReferenceEquals(http, listener))
                    {
                        http = null;
                        serverActive = false;
                    }
                }
                CloseListener(listener);
            }

            // raised after the server was shut down and outside of the try block above
            // so that an exception of a subscriber is not reported as a server error
            if (receivedArgs != null)
            {
                i5Debug.Log("Redirect was received. Server stopped", this);
                RedirectReceived?.Invoke(this, receivedArgs);
            }
        }

        /// <summary>
        /// Checks if the given listener is the one of the currently running server
        /// </summary>
        /// <param name="listener">The listener to check</param>
        /// <returns>Returns true if the server is active and uses this listener</returns>
        private bool IsCurrentListener(HttpListener listener)
        {
            lock (serverLock)
            {
                return serverActive && ReferenceEquals(http, listener);
            }
        }

        /// <summary>
        /// Closes a listener without throwing
        /// </summary>
        /// <param name="listener">The listener to close; can be null</param>
        private static void CloseListener(HttpListener listener)
        {
            if (listener == null)
            {
                return;
            }
            try
            {
                listener.Close();
            }
            catch (Exception)
            {
                // closing an already closed listener must not cause errors
            }
        }

        /// <summary>
        /// Generates a redirect URI where the server can listen for the redirect
        /// </summary>
        /// <param name="protocol">Specify a custom URI schema.
        /// If the app version of this registers as a handler for the URI schema, the app will be opened again.</param>
        /// <returns>Returns a free URI where the server can listen</returns>
        public string GenerateListeningUri(string protocol = "http")
        {
            string redirectUri = protocol + "://" + IPAddress.Loopback + ":" + GetUnusedPort() + "/";
            ListeningUri = redirectUri;
            return redirectUri;
        }

        /// <summary>
        /// Gets an unused port on which the server can listen
        /// </summary>
        /// <returns>Returns the unused port</returns>
        private static int GetUnusedPort()
        {
            TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }
    }
}
