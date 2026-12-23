using TMPro;
using UnityEngine;

public class AmmoUI : MonoBehaviour
{
    public BoltActionRifle rifle;
    public TMP_Text ammoText;

    private void Awake()
    {
        GuiFonts.Heading(ammoText);
    }

    private void Update()
    {
        if (ammoText == null)
        {
            return;
        }

        // Nobody to count for: dead, or on the deploy screen.
        if (rifle == null)
        {
            ammoText.text = "";
            return;
        }

        if (rifle.IsReloading)
        {
            ammoText.text = "Reloading...";
            return;
        }

        if (rifle.IsEmpty)
        {
            ammoText.text = "Empty | " + rifle.ReserveAmmo;
            return;
        }

        ammoText.text = rifle.CurrentAmmo + " / " + rifle.ReserveAmmo;
    }
}