namespace AeroDynasty.ViewModels.Management
{
    /// <summary>
    /// One entry of a dropdown on the Service page. A wrapper rather than the enum value itself:
    /// ComboInput's string SelectedValue would otherwise accept the enum as text and lose the selection.
    /// </summary>
    public class ServiceOption<T>
    {
        public T Value { get; }
        public string Name => Value.ToString();

        public ServiceOption(T value)
        {
            Value = value;
        }
    }
}
