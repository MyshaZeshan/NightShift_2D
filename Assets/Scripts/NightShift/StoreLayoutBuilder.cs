using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;
using System.Collections.Generic;

namespace NightShiftLastCheckout
{
    /// <summary>Builds only the retail floor. Restricted rooms are separate Unity scenes.</summary>
    public static class StoreLayoutBuilder
    {
        public static readonly Vector2 PlayerStart = new Vector2(-16f, -8.1f);
        public static readonly Vector2 CashierStart = new Vector2(0f, -7.9f);
        public static readonly Vector2 CheckoutPosition = new Vector2(0f, -9.1f);
        public static readonly Vector2 ExitPosition = new Vector2(0f, -10.25f);
        static readonly float[] NorthDoors = { -14f, -7f, 0f, 7f, 14f };
        static readonly Vector2[] productSpawnPoints = CreateProductSpawnPoints();
        public static IReadOnlyList<Vector2> ProductSpawnPoints => productSpawnPoints;

        static Vector2[] CreateProductSpawnPoints()
        {
            var locations = new List<Vector2>();
            float[] lanes = { -10f, -6f, -2f, 2f, 6f, 10f, 14f };
            float[] crossAisles = { -7.2f, -3.45f, 0f, 3.45f };
            foreach (float y in crossAisles)
            foreach (float x in lanes)
            {
                // Keep the east-side display table's collision clear.
                if (Mathf.Approximately(x, 14f) && Mathf.Approximately(y, -3.45f)) continue;
                locations.Add(new Vector2(x, y));
            }
            return locations.ToArray();
        }

        public static void Build(ShoppingList list, Inventory inventory, CountdownTimer timer, CashierAI cashier)
        {
            BuildFloor();
            BuildBoundaries();
            BuildAisles();
            BuildCheckoutAndProducts(list, inventory);
            BuildFixtures();
            BuildDoors(inventory);
        }

        static void BuildFloor()
        {
            var gridObject = new GameObject("Retail floor Grid");
            var grid = gridObject.AddComponent<Grid>(); grid.cellSize = Vector3.one;
            var mapObject = new GameObject("Clean and scuffed floor Tilemap"); mapObject.transform.SetParent(grid.transform, false);
            var tilemap = mapObject.AddComponent<Tilemap>();
            var renderer = mapObject.AddComponent<TilemapRenderer>(); renderer.sortingOrder = -100;
            var clean = MakeTile("Clean tile", ArtSprites.Get("tile_clean", 48, true), new Color(.96f, .96f, .94f));
            var dirty = MakeTile("Scuffed tile", ArtSprites.Get("tile_dirty", 48, true), new Color(.78f, .78f, .79f));
            for (int y = -10; y <= 8; y++)
            for (int x = -18; x <= 17; x++)
            {
                int grime = Mathf.Abs((x * 13 + y * 19) % 17);
                tilemap.SetTile(new Vector3Int(x, y, 0), grime == 0 || grime == 7 ? dirty : clean);
            }
            tilemap.CompressBounds();
        }

        static Tile MakeTile(string name, Sprite sprite, Color tint)
        {
            var tile = ScriptableObject.CreateInstance<Tile>(); tile.name = name; tile.sprite = sprite;
            tile.color = tint; tile.colliderType = Tile.ColliderType.None; return tile;
        }

        static void BuildBoundaries()
        {
            // North wall has five deliberate room doorways; east wall has the Safe Room door.
            for (int x = -19; x <= 18; x++)
            {
                if (!NearAny(x, NorthDoors, .25f)) Wall(new Vector2(x, 9f), false, "North store wall");
                if (Mathf.Abs(x) > .75f) Wall(new Vector2(x, -10.5f), false, "Storefront wall");
            }
            for (int y = -10; y <= 8; y++)
            {
                Wall(new Vector2(-19f, y), true, "West store wall");
                if (Mathf.Abs(y) > .65f) Wall(new Vector2(18f, y), true, "East store wall");
            }
        }

        static bool NearAny(float value, float[] points, float radius)
        {
            foreach (float point in points) if (Mathf.Abs(value - point) <= radius) return true;
            return false;
        }

        static void Wall(Vector2 position, bool vertical, string name)
        {
            var obj = new GameObject(name); obj.transform.position = position;
            if (vertical) obj.transform.rotation = Quaternion.Euler(0, 0, 90f);
            var sprite = ArtSprites.Get("wall_brick", 64, true);
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.spriteSortPoint = SpriteSortPoint.Pivot;
            float spriteScale = .98f / Mathf.Max(.01f, Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y));
            obj.transform.localScale = new Vector3(spriteScale, spriteScale, 1f);
            obj.layer = 2;
            renderer.sortingOrder = -2;
            obj.AddComponent<YSort>().baseOrder = -2;
            var collider = obj.AddComponent<BoxCollider2D>(); collider.size = new Vector2(1f / obj.transform.localScale.x, .62f / obj.transform.localScale.y);
            obj.AddComponent<ShadowCaster2D>();
        }

        static void BuildAisles()
        {
            // Seven substantial north-south shelf runs match the reference map, with cross-aisle openings.
            float[] columns = { -12f, -8f, -4f, 0f, 4f, 8f, 12f };
            float[] rows = { -5.25f, -1.75f, 1.75f, 5.25f };
            for (int aisle = 0; aisle < columns.Length; aisle++)
            for (int segment = 0; segment < rows.Length; segment++)
            {
                Sprite art = ArtSprites.Get((aisle + segment) % 3 == 0 ? "shelf_c" : (aisle + segment) % 2 == 0 ? "shelf_b" : "shelf_a", 64, true);
                // Keep the full-size shelf art. Wider row spacing creates visible, walkable cross-aisles.
                // These shelves rotate 90 degrees, so collider height is the first size below.
                var shelf = NewArt("Grocery aisle shelf", new Vector2(columns[aisle], rows[segment]), art, 2.65f, 2.1f, 1, true,
                    new Vector2(1.5f, .58f), 90f);
                shelf.AddComponent<ShadowCaster2D>();
            }
            // Retail end displays sit against the side walls so the central shopping paths stay clear.
            NewArt("Produce display", new Vector2(-16.1f, 1.7f), ArtSprites.Get("display_table_new", 64, true), 3f, 2.05f, 5, true, new Vector2(2.35f, 1.05f));
            NewArt("Grocery display", new Vector2(15.9f, -2.5f), ArtSprites.Get("display_table_new", 64, true), 3f, 2.05f, 5, true, new Vector2(2.35f, 1.05f));
            NewArt("Seasonal produce stand", new Vector2(-16.1f, -4.3f), ArtSprites.Prop("Produce stand"), 2.1f, 1.95f, 5, true, new Vector2(1.2f, .95f));
        }

        static void BuildCheckoutAndProducts(ShoppingList list, Inventory inventory)
        {
            foreach (float x in new[] { -12f, -6f, 0f, 6f, 12f })
            {
                var lane = NewArt("Checkout lane", new Vector2(x, -9f), ArtSprites.Get("checkout_new", 64, true), 4.7f, 1.65f, 4, true,
                    new Vector2(4.35f, .78f));
                if (Mathf.Abs(x) < .01f)
                {
                    var checkout = lane.AddComponent<CheckoutCounter>(); checkout.shoppingList = list;
                }
            }
            foreach (float x in new[] { -9f, 9f })
                NewArt("Shopping basket stack", new Vector2(x, -8.1f), ArtSprites.Prop("Basket"), 1.2f, 1.05f, 8, false);

            var goods = new[]
            {
                ("Apples", new Vector2(-12f, -7f)), ("Milk", new Vector2(-10f, -2.1f)),
                ("Bread", new Vector2(-2f, 2.8f)), ("Cereal", new Vector2(6f, -.2f)), ("Coffee", new Vector2(14f, 5.9f))
            };
            foreach (var item in goods)
            {
                Vector2 position = list ? list.ProductLocation(item.Item1, item.Item2) : item.Item2;
                var product = NewArt(item.Item1, position, ArtSprites.Prop(item.Item1), 1f, 1.15f, 20, false);
                var collider = product.AddComponent<CircleCollider2D>(); collider.radius = .4f / product.transform.localScale.x;
                var pickup = product.AddComponent<ProductPickup>(); pickup.productName = item.Item1; pickup.shoppingList = list; pickup.inventory = inventory;
                product.AddComponent<PickupBob>();
                if (list.IsCompleted(item.Item1)) product.SetActive(false);
            }
        }

        static void BuildFixtures()
        {
            foreach (float x in new[] { -10.5f, -3.5f, 3.5f, 10.5f })
                NewArt("Walk-in refrigerator bank", new Vector2(x, 7.95f), ArtSprites.Get("fridge_row", 64, true), 5.2f, 2.45f, 2, true,
                    new Vector2(4.8f, .9f), 0f, new Vector2(0f, -.82f));
            foreach (Vector2 position in new[]
            {
                new Vector2(-17f, -6.6f), new Vector2(16.2f, -7.6f), new Vector2(-16.5f, 4.3f), new Vector2(16.3f, 4.8f)
            })
                NewArt("Shopping cart", position, ArtSprites.Prop("Shopping cart"), 1.2f, 1f, 8, true, new Vector2(.92f, .66f));
            foreach (Vector2 position in new[] { new Vector2(-15.2f, -1.5f), new Vector2(15.2f, 2.3f) })
                NewArt("Wall freezer", position, ArtSprites.Get("freezer_row", 64, true), 3.35f, 2.2f, 3, true, new Vector2(2.85f, .9f), 0f, new Vector2(0f, -.5f));

            for (int y = -3; y <= 5; y += 4)
            for (int x = -13; x <= 13; x += 6)
            {
                var lightObject = new GameObject("Fluorescent pool"); lightObject.transform.position = new Vector2(x, y);
                var light = lightObject.AddComponent<Light2D>(); light.lightType = Light2D.LightType.Point;
                light.color = new Color(1f, .86f, .72f); light.intensity = 1f; light.pointLightOuterRadius = 5f; light.shadowsEnabled = true;
                lightObject.AddComponent<FluorescentFlicker>();
            }
        }

        static void BuildDoors(Inventory inventory)
        {
            AddPortal("Storage Door", new Vector2(-14f, 8f), "StorageRoom", new Vector2(0f, -2.7f), "Storage Room");
            AddPortal("Staff Room Door", new Vector2(-7f, 8f), "StaffRoom", new Vector2(0f, -2.7f), "Staff Room");
            AddPortal("Manager Office Door", new Vector2(0f, 8f), "ManagersOffice", new Vector2(0f, -2.7f), "Manager's Office");
            AddPortal("Security Door", new Vector2(7f, 8f), "SecurityRoom", new Vector2(0f, -2.7f), "Security Room");
            AddPortal("Freezer Door", new Vector2(14f, 8f), "FreezerRoom", new Vector2(0f, -2.7f), "Freezer Room");
            AddPortal("Safe Room Door", new Vector2(17.3f, 0f), "SafeRoom", new Vector2(0f, -2.7f), "Safe Room", true);

            var exit = NewArt("Exit door", ExitPosition, ArtSprites.Get("exit_door", 96), 2.4f, 2.2f, 8, true, new Vector2(1.2f, 1.45f));
            var exitCollider = exit.GetComponent<BoxCollider2D>(); exitCollider.isTrigger = false;
            var exitDoor = exit.AddComponent<ExitDoor>(); exitDoor.inventory = inventory; exit.AddComponent<ExitVisual>().door = exitDoor;
            var sign = NewArt("OPEN sign", new Vector2(0, -7.7f), PixelArtFactory.Prop("OPEN sign"), 1.15f, .5f, 12, false);
            sign.AddComponent<DayNightSign>();
        }

        static void AddPortal(string label, Vector2 position, string scene, Vector2 spawn, string roomName, bool vertical = false)
        {
            var art = ArtSprites.Get("door_employee_new", 64, true);
            var obj = NewArt(label, position, art, vertical ? 1.2f : 1.35f, vertical ? 1.8f : 1.5f, 7, true,
                vertical ? new Vector2(.3f, .95f) : new Vector2(.95f, .3f));
            var door = obj.AddComponent<RoomSceneDoor>(); door.destinationScene = scene; door.destinationSpawn = spawn; door.destinationLabel = roomName;
        }

        static GameObject NewArt(string name, Vector2 position, Sprite art, float width, float height, int order, bool solid,
            Vector2 colliderWorldSize = default, float rotation = 0f, Vector2 colliderOffsetWorld = default)
        {
            var obj = new GameObject(name); obj.transform.position = position; obj.transform.rotation = Quaternion.Euler(0, 0, rotation);
            if (solid) obj.layer = 2;
            var sprite = obj.AddComponent<SpriteRenderer>(); sprite.sprite = art ? art : PixelArtFactory.Prop(name);
            sprite.spriteSortPoint = SpriteSortPoint.Pivot; sprite.sortingOrder = order;
            float scale = Mathf.Min(width / Mathf.Max(.01f, sprite.sprite.bounds.size.x), height / Mathf.Max(.01f, sprite.sprite.bounds.size.y));
            float sx = scale, sy = scale;
            obj.transform.localScale = new Vector3(sx, sy, 1f);
            if (order >= 0) obj.AddComponent<YSort>().baseOrder = order;
            if (solid)
            {
                var box = obj.AddComponent<BoxCollider2D>();
                Vector2 colliderSize = colliderWorldSize == default ? new Vector2(width * .8f, height * .35f) : colliderWorldSize;
                box.size = new Vector2(colliderSize.x / sx, colliderSize.y / sy);
                box.offset = new Vector2(colliderOffsetWorld.x / sx, colliderOffsetWorld.y / sy);
            }
            return obj;
        }
    }
}
