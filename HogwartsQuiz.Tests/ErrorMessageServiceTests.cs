using System;
using System.Net;
using System.Net.Http;
using System.Net.WebSockets;
using System.Runtime.Serialization;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using HogwartsQuiz.Services;

namespace HogwartsQuiz.Tests
{
    [TestClass]
    public class ErrorMessageServiceTests
    {
        [TestMethod]
        public void GetMessage_NetworkError_ReturnsMessage()
        {
            var exception = new HttpRequestException();

            string result =
                ErrorMessageService.GetMessage(exception);

            Assert.AreEqual(
                "Не удалось подключиться к серверу. " +
                "Проверьте сетевое подключение.",
                result);
        }

        [TestMethod]
        public void GetMessage_WebSocketError_ReturnsMessage()
        {
            var exception = new WebSocketException();

            string result =
                ErrorMessageService.GetMessage(exception);

            Assert.AreEqual(
                "Соединение с игровым сервером " +
                "недоступно или было потеряно.",
                result);
        }

        [TestMethod]
        public void GetMessage_Timeout_ReturnsMessage()
        {
            var exception = new TimeoutException();

            Assert.AreEqual(
                "Превышено время ожидания сервера.",
                ErrorMessageService.GetMessage(exception));
        }

        [TestMethod]
        public void GetMessage_CanceledOperation_ReturnsMessage()
        {
            var exception = new OperationCanceledException();

            Assert.AreEqual(
                "Операция отменена или превышено " +
                "время ожидания сервера.",
                ErrorMessageService.GetMessage(exception));
        }

        [TestMethod]
        public void GetMessage_JsonError_ReturnsMessage()
        {
            var exception = new JsonException();

            Assert.AreEqual(
                "Сервер вернул данные " +
                "в некорректном формате.",
                ErrorMessageService.GetMessage(exception));
        }

        [TestMethod]
        public void GetMessage_SerializationError_ReturnsMessage()
        {
            var exception = new SerializationException();

            Assert.AreEqual(
                "Не удалось обработать данные, " +
                "полученные от сервера.",
                ErrorMessageService.GetMessage(exception));
        }

        [TestMethod]
        public void GetMessage_InvalidOperation_ReturnsOriginalMessage()
        {
            var exception = new InvalidOperationException(
                "Игра уже запущена.");

            Assert.AreEqual(
                "Игра уже запущена.",
                ErrorMessageService.GetMessage(exception));
        }

        [TestMethod]
        public void GetMessage_ArgumentError_ReturnsOriginalMessage()
        {
            var exception = new ArgumentException(
                "Некорректный PIN-код.");

            Assert.AreEqual(
                "Некорректный PIN-код.",
                ErrorMessageService.GetMessage(exception));
        }

        [TestMethod]
        public void GetMessage_UnknownError_ReturnsDefaultMessage()
        {
            var exception = new Exception();

            Assert.AreEqual(
                "Произошла непредвиденная ошибка. " +
                "Попробуйте выполнить действие позже.",
                ErrorMessageService.GetMessage(exception));
        }

        [TestMethod]
        [DataRow(400, "Сервер отклонил запрос. Проверьте введённые данные.")]
        [DataRow(401, "Необходима авторизация.")]
        [DataRow(403, "Недостаточно прав для выполнения действия.")]
        [DataRow(404, "Запрашиваемый ресурс не найден на сервере.")]
        [DataRow(408, "Превышено время ожидания запроса.")]
        [DataRow(409, "Действие невозможно в текущем состоянии игры.")]
        [DataRow(422, "Сервер не смог обработать переданные данные.")]
        [DataRow(429, "Слишком много запросов. Попробуйте немного позже.")]
        [DataRow(500, "Внутренняя ошибка сервера.")]
        [DataRow(502, "Ошибка взаимодействия серверов.")]
        [DataRow(503, "Сервер временно недоступен.")]
        [DataRow(504, "Сервер не ответил вовремя.")]
        [DataRow(418, "Ошибка сервера. Код: 418.")]
        public void GetMessage_HttpStatusCode_ReturnsCorrectMessage(
            int statusCode, string expected)
        {
            var exception = new HttpRequestException(
                "HTTP error",
                null,
                (HttpStatusCode)statusCode);

            Assert.AreEqual(
                expected,
                ErrorMessageService.GetMessage(exception));
        }
    }
}