namespace AeroDynasty.Core.Services
{
    /// <summary>An <see cref="OperationResult"/> that also hands back what the operation made.</summary>
    public class OperationResult<T> : OperationResult
    {
        /// <summary>What was made; the type's default when the operation was refused.</summary>
        public T Value { get; }

        private OperationResult(bool success, string reason, T value) : base(success, reason)
        {
            Value = value;
        }

        public static OperationResult<T> Ok(T value) => new OperationResult<T>(true, null, value);

        public static new OperationResult<T> Fail(string reason) => new OperationResult<T>(false, reason, default(T));
    }
}
