namespace Accessibility
{
    interface IZone
    {
        int GetCardCount();
        Card GetCardAtSlot(int slot);
        int FindCardPos(Card card);
    }
}