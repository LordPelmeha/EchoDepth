using UnityEngine;

public class KeycardPickup : MonoBehaviour, IInteractable
{
    [SerializeField] private string _itemId = "keycard";
    [SerializeField] private GameObject _prompt;
    [SerializeField] private Transform _playerTransform;

    private bool _loggedMissingInventory;
    private bool _playerFound;

    public bool IsAvailable => true;

    private void Awake()
    {
        if (_playerTransform == null)
        {
            var ph = FindFirstObjectByType<PlayerHealth>();
            if (ph != null) _playerTransform = ph.transform;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other == null) return;
        if (other.GetComponent<PlayerHealth>() != null || other.GetComponentInParent<PlayerHealth>() != null)
            InteractionRegistry.Register(this);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other == null) return;
        if (other.GetComponent<PlayerHealth>() != null || other.GetComponentInParent<PlayerHealth>() != null)
            InteractionRegistry.Unregister(this);
    }

    private void OnDisable()
    {
        InteractionRegistry.Unregister(this);
    }

    private void OnDestroy()
    {
        InteractionRegistry.Unregister(this);
    }

    private void Update()
    {
        UpdatePrompt();
    }

    private void UpdatePrompt()
    {
        if (_prompt == null) return;
        bool show = false;
        if (_playerTransform != null)
        {
            var nearest = InteractionRegistry.GetNearest(_playerTransform.position);
            show = nearest == this && IsAvailable;
        }
        _prompt.SetActive(show);
    }

    private Inventory GetInventory()
    {
        var mgr = InventoryManager.Instance;
        if (mgr == null || mgr.Inventory == null)
        {
            if (!_loggedMissingInventory)
            {
                Debug.LogError("KeycardPickup: InventoryManager or Inventory missing", this);
                _loggedMissingInventory = true;
            }
            return null;
        }
        return mgr.Inventory;
    }

    public void Interact()
    {
        var inv = GetInventory();
        if (inv == null) return;
        inv.Add(_itemId);
        Destroy(gameObject);
    }
}
