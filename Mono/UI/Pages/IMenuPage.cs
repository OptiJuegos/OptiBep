namespace OptiBep
{
    public interface IMenuPage
    {
        string Id { get; }
        string Label { get; }
        void Draw(MenuContext context);
    }
}
