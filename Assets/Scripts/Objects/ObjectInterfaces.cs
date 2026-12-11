// the two small contracts the objects in the world use.
// the namespace stays IObjects, because CustomPlayerController refers to it
namespace IObjects
{
    // something a PressurePlate can switch on and off (the Door is one)
    public interface IPowered
    {
        void SwitchOn();
        void SwitchOff();
    }
    
    public interface IPlayerContact
    {
        void OnPlayerContact(CustomPlayerController player);
    }
}
