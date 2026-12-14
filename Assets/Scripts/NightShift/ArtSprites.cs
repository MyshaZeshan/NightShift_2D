using System.Collections.Generic;
using UnityEngine;

namespace NightShiftLastCheckout
{
    /// <summary>Loads the user's cropped, transparent art from Resources and preserves sharp sampling.</summary>
    public static class ArtSprites
    {
        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        public static Sprite Get(string key, float pixelsPerUnit = 64, bool centered = false)
        {
            string cacheKey = key + "@" + pixelsPerUnit + (centered ? "c" : "b");
            if (sprites.TryGetValue(cacheKey, out var cached) && cached) return cached;
            var texture = Resources.Load<Texture2D>("NightShiftArt/" + key);
            if (!texture) return null;
            texture.filterMode = FilterMode.Point; texture.wrapMode = TextureWrapMode.Clamp;
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), centered ? new Vector2(.5f, .5f) : new Vector2(.5f, 0), pixelsPerUnit, 0, SpriteMeshType.FullRect);
            sprite.name = key; sprites[cacheKey] = sprite; return sprite;
        }

        public static Sprite Prop(string name)
        {
            switch (name)
            {
                case "Apples": return Get("apples");
                case "Milk": return Get("milk");
                case "Bread": return Get("bread");
                case "Cereal": return Get("cereal");
                case "Coffee": return Get("coffee");
                case "Key card": return Get("safe_exit_card", 64, true);
                case "Aisle shelf": return Get("shelf_a", 64, true);
                case "Checkout counter": return Get("checkout_new", 64, true);
                case "Exit door": return Get("exit_door", 96);
                case "Staff room": return Get("staff_room", 64, true);
                case "Cooler": return Get("fridge_row", 64, true);
                case "Shopping cart": return Get("shopping_cart", 64, true);
                case "Basket": return Get("basket_new", 64, true);
                case "Display table": return Get("display_table_new", 64, true);
                case "Produce stand": return Get("produce_stand", 64, true);
                case "Employee door": return Get("employee_door", 64, true);
                case "Wall panel": return Get("wall_panel", 64, true);
                case "Checkout night": return Get("checkout_night", 96);
                case "Room wall": return Get("wall_brick", 64, true);
                case "Storage boxes": return Get("storage_boxes", 64, true);
                case "Storage shelf": return Get("storage_shelf", 64, true);
                case "Cleaning cart": return Get("cleaning_cart", 64, true);
                case "Staff lockers": return Get("staff_lockers", 64, true);
                case "Staff table": return Get("staff_table", 64, true);
                case "Staff board": return Get("staff_board", 64, true);
                case "Employee bags": return Get("employee_bags", 64, true);
                case "Coat rack": return Get("coat_rack", 64, true);
                case "Staff diary": return Get("staff_diary", 64, true);
                case "Employee badge": return Get("employee_badge", 64, true);
                case "Office desk": return Get("office_desk", 64, true);
                case "Office files": return Get("office_files", 64, true);
                case "Office safe": return Get("office_safe", 64, true);
                case "Security monitors": return Get("security_monitors", 64, true);
                case "Security console": return Get("security_console", 64, true);
                case "Security rack": return Get("security_rack", 64, true);
                case "Freezer rack": return Get("freezer_rack", 64, true);
                case "Freezer chest": return Get("freezer_chest", 64, true);
                case "Safe lockers": return Get("safe_lockers", 64, true);
                case "Safe desk": return Get("safe_desk", 64, true);
                case "Safe vault": return Get("safe_vault", 64, true);
                case "Safe blueprint": return Get("safe_blueprint", 64, true);
                default: return null;
            }
        }
    }
}
