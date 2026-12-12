namespace PriceDesk.Shared.Ai;

public sealed class AiUnavailableException(string message, Exception? innerException = null) : Exception(message, innerException);
