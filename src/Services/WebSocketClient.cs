using System;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace RevitGeminiChat
{
    /// <summary>
    /// WebSocket client for communicating with Python MCP server
    /// </summary>
    public class WebSocketClient : IDisposable
    {
        private ClientWebSocket _webSocket;
        private readonly string _serverUrl;
        private readonly CancellationTokenSource _cancellationTokenSource;
        private Task _receiveTask;
        private bool _isDisposed;

        public event EventHandler<string> MessageReceived;
        public event EventHandler Connected;
        public event EventHandler Disconnected;
        public event EventHandler<Exception> Error;

        public bool IsConnected => _webSocket?.State == WebSocketState.Open;

        public WebSocketClient(string serverUrl = "ws://localhost:8765")
        {
            _serverUrl = serverUrl;
            _cancellationTokenSource = new CancellationTokenSource();
        }

        /// <summary>
        /// Connect to the MCP server
        /// </summary>
        public async Task<bool> ConnectAsync()
        {
            try
            {
                _webSocket = new ClientWebSocket();
                await _webSocket.ConnectAsync(new Uri(_serverUrl), _cancellationTokenSource.Token);

                // Start listening for messages
                _receiveTask = Task.Run(ReceiveLoop, _cancellationTokenSource.Token);

                Connected?.Invoke(this, EventArgs.Empty);
                return true;
            }
            catch (Exception ex)
            {
                Error?.Invoke(this, ex);
                return false;
            }
        }

        /// <summary>
        /// Send initialization message with project context
        /// </summary>
        public async Task<bool> SendInitAsync(string projectContext)
        {
            var message = new
            {
                type = "init",
                project_context = projectContext
            };

            return await SendMessageAsync(message);
        }

        /// <summary>
        /// Send user message to the server
        /// </summary>
        public async Task<bool> SendUserMessageAsync(string userMessage)
        {
            var message = new
            {
                type = "user_message",
                message = userMessage
            };

            return await SendMessageAsync(message);
        }

        /// <summary>
        /// Send user message with image attachment to the server
        /// </summary>
        public async Task<bool> SendUserMessageWithImageAsync(string userMessage, string imageBase64)
        {
            var message = new
            {
                type = "user_message",
                message = userMessage,
                image = imageBase64
            };

            return await SendMessageAsync(message);
        }

        /// <summary>
        /// Send function execution result back to server
        /// </summary>
        public async Task<bool> SendFunctionResponseAsync(string functionName, string result)
        {
            var message = new
            {
                type = "function_response",
                function_name = functionName,
                result = result
            };

            return await SendMessageAsync(message);
        }

        /// <summary>
        /// Send cancel request to stop current AI response
        /// </summary>
        public async Task<bool> SendCancelAsync()
        {
            var message = new
            {
                type = "cancel"
            };

            return await SendMessageAsync(message);
        }

        /// <summary>
        /// Send a JSON message to the server
        /// </summary>
        private async Task<bool> SendMessageAsync(object message)
        {
            if (!IsConnected)
            {
                Error?.Invoke(this, new InvalidOperationException("WebSocket is not connected"));
                return false;
            }

            try
            {
                string json = JsonConvert.SerializeObject(message);
                byte[] buffer = Encoding.UTF8.GetBytes(json);

                await _webSocket.SendAsync(
                    new ArraySegment<byte>(buffer),
                    WebSocketMessageType.Text,
                    true,
                    _cancellationTokenSource.Token
                );

                return true;
            }
            catch (Exception ex)
            {
                Error?.Invoke(this, ex);
                return false;
            }
        }

        /// <summary>
        /// Continuously receive messages from the server
        /// </summary>
        private async Task ReceiveLoop()
        {
            var buffer = new byte[1024 * 4];

            try
            {
                while (!_isDisposed && _webSocket?.State == WebSocketState.Open && !_cancellationTokenSource.Token.IsCancellationRequested)
                {
                    var stringBuilder = new StringBuilder();

                    WebSocketReceiveResult result;
                    do
                    {
                        result = await _webSocket.ReceiveAsync(
                            new ArraySegment<byte>(buffer),
                            _cancellationTokenSource.Token
                        );

                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            if (!_isDisposed)
                            {
                                try
                                {
                                    await _webSocket.CloseAsync(
                                        WebSocketCloseStatus.NormalClosure,
                                        string.Empty,
                                        CancellationToken.None
                                    );
                                }
                                catch
                                {
                                    // Ignore close errors
                                }
                                Disconnected?.Invoke(this, EventArgs.Empty);
                            }
                            return;
                        }

                        stringBuilder.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                    }
                    while (!result.EndOfMessage && !_isDisposed);

                    if (!_isDisposed)
                    {
                        string message = stringBuilder.ToString();
                        MessageReceived?.Invoke(this, message);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Normal cancellation
            }
            catch (WebSocketException)
            {
                // WebSocket was closed or aborted
            }
            catch (ObjectDisposedException)
            {
                // Object was disposed during operation
            }
            catch (Exception ex)
            {
                if (!_isDisposed)
                {
                    Error?.Invoke(this, ex);
                }
            }
            finally
            {
                if (!_isDisposed)
                {
                    Disconnected?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        /// <summary>
        /// Disconnect from the server
        /// </summary>
        public async Task DisconnectAsync()
        {
            if (_isDisposed)
                return;

            try
            {
                // Cancel the receive loop first
                _cancellationTokenSource?.Cancel();

                // Wait a bit for the receive loop to stop
                if (_receiveTask != null)
                {
                    try
                    {
                        await Task.WhenAny(_receiveTask, Task.Delay(1000));
                    }
                    catch
                    {
                        // Ignore timeout
                    }
                }

                // Close the WebSocket if still open
                if (_webSocket?.State == WebSocketState.Open)
                {
                    using var closeTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                    await _webSocket.CloseAsync(
                        WebSocketCloseStatus.NormalClosure,
                        "Client disconnecting",
                        closeTimeout.Token
                    );
                }
            }
            catch
            {
                // Ignore errors during disconnect
            }
        }

        public void Dispose()
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
            _cancellationTokenSource?.Cancel();
            _cancellationTokenSource?.Dispose();
            _webSocket?.Dispose();
        }
    }
}
