namespace HogwartsQuiz.Configuration
{
    public static class ServerConfig
    {
        // Базовый адрес REST API
        public static string ApiBaseUrl { get; set; }
            = "http://185.81.182.35:8000";

        // Адрес WebSocket-сервера
        public static string WebSocketUrl { get; set; }
            = "ws://185.81.182.35:8000/api/ws/host";

        // Максимальное время ожидания HTTP-запроса
        public const int RequestTimeoutSeconds = 15;

        // Интервал между попытками переподключения
        public const int ReconnectDelaySeconds = 2;

        // Время восстановления соединения
        public const int ReconnectTimeoutSeconds = 10;
    }
}
