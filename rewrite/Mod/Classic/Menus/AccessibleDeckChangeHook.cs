namespace Accessibility
{
    interface AccessibleDeckChangeHook
    {
        bool ShouldRun(CollectionDeck deck);
        void Run(CollectionDeck deck);
    }
}