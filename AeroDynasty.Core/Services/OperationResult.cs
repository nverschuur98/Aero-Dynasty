namespace AeroDynasty.Core.Services
{
    /// <summary>
    /// The answer of an operation that can be refused: whether it happened and, when it did not, why - a
    /// sentence the player could read. A refused operation has changed nothing.
    /// </summary>
    public class OperationResult
    {
        public bool Success { get; }

        /// <summary>Why it was refused; null when it succeeded.</summary>
        public string Reason { get; }

        protected OperationResult(bool success, string reason)
        {
            Success = success;
            Reason = reason;
        }

        public static OperationResult Ok() => new OperationResult(true, null);

        public static OperationResult Fail(string reason) => new OperationResult(false, reason);
    }
}
