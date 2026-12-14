using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

namespace NightShiftLastCheckout
{
    /// <summary>Builds one isolated room in the currently loaded room scene.</summary>
    public static class RoomLayoutBuilder
    {
        const float HalfWidth = 8f;
        const float HalfHeight = 6f;

        public static void Build(string sceneName)
        {
            BuildFloor(sceneName == "FreezerRoom");
            BuildWalls();
            BuildRoomContents(sceneName);
            AddReturnDoor(sceneName);
            AddCeilingLight(sceneName == "FreezerRoom" ? new Color(.58f, .8f, 1f) : new Color(1f, .8f, .62f));
            if (sceneName == "SafeRoom") BuildSafeZone();
        }

        static void BuildFloor(bool cold)
        {
            var root = new GameObject("Room floor grid");
            root.AddComponent<Grid>();
            var map = new GameObject("Room floor tilemap", typeof(Tilemap), typeof(TilemapRenderer));
            map.transform.SetParent(root.transform, false);
            map.GetComponent<TilemapRenderer>().sortingOrder = -100;
            var tilemap = map.GetComponent<Tilemap>();
            var sprite = ArtSprites.Get(cold ? "tile_dirty" : "tile_clean", 48, true);
            var tile = ScriptableObject.CreateInstance<Tile>(); tile.name = cold ? "Cold tile" : "Room tile";
            tile.sprite = sprite; tile.color = cold ? new Color(.65f, .8f, 1f) : Color.white; tile.colliderType = Tile.ColliderType.None;
            for (int y = -6; y <= 5; y++)
            for (int x = -8; x <= 7; x++) tilemap.SetTile(new Vector3Int(x, y, 0), tile);
        }

        static void BuildWalls()
        {
            for (int x = -8; x <= 7; x++)
            {
                Wall(new Vector2(x, HalfHeight), false);
                if (Mathf.Abs(x) > .7f) Wall(new Vector2(x, -HalfHeight), false);
            }
            for (int y = -5; y <= 5; y++)
            {
                Wall(new Vector2(-HalfWidth, y), true);
                Wall(new Vector2(HalfWidth, y), true);
            }
        }

        static void Wall(Vector2 position, bool vertical)
        {
            var obj = new GameObject("Room wall"); obj.transform.position = position;
            if (vertical) obj.transform.rotation = Quaternion.Euler(0, 0, 90f);
            PlaceSprite(obj, ArtSprites.Get("wall_plaster", 64, true), 1f, .72f, -2, true, new Vector2(1f, .62f));
            obj.AddComponent<YSort>().baseOrder = -2;
        }

        static void BuildRoomContents(string scene)
        {
            switch (scene)
            {
                case "StorageRoom":
                    for (int i = 0; i < 3; i++)
                        Prop("Stock shelf", new Vector2(-5.1f + i * 5.1f, 3.25f), "storage_shelf", 4.5f, 2.25f, true, new Vector2(3.9f, .8f));
                    Prop("Back stock boxes", new Vector2(-5.65f, -.15f), "storage_boxes", 2.8f, 2.4f, true, new Vector2(2.1f, 1.5f));
                    Prop("Overflow stock boxes", new Vector2(5.55f, -.1f), "storage_boxes", 2.8f, 2.4f, true, new Vector2(2.1f, 1.5f));
                    Prop("Cleaning supplies", new Vector2(-5.6f, -3.25f), "cleaning_cart", 2.1f, 2.25f, true, new Vector2(1.25f, .9f));
                    Prop("Pallet stack", new Vector2(5.45f, -3.15f), "storage_boxes", 2.6f, 1.8f, true, new Vector2(1.9f, 1.1f));
                    break;
                case "StaffRoom":
                    Prop("Staff lockers", new Vector2(-.6f, 3.35f), "staff_lockers", 7.8f, 2.45f, true, new Vector2(6.8f, .8f));
                    Prop("Break room table", new Vector2(-2.2f, -.35f), "staff_table", 5.25f, 3f, true, new Vector2(3.5f, 1.4f));
                    Prop("Staff notice board", new Vector2(5.25f, 3.25f), "staff_board", 2.45f, 2f, false, Vector2.zero);
                    Prop("Employee coat and bags", new Vector2(5.45f, -.05f), "employee_bags", 3.1f, 2.1f, false, Vector2.zero);
                    Prop("Coat rack", new Vector2(5.4f, -3.3f), "coat_rack", 2.1f, 2.45f, true, new Vector2(1.05f, .75f));
                    break;
                case "ManagersOffice":
                    Prop("Manager desk", new Vector2(-2.1f, 1.8f), "office_desk", 4.7f, 2.65f, true, new Vector2(3.4f, 1.15f));
                    Prop("Filing cabinets", new Vector2(5.25f, 3.15f), "office_files", 3.35f, 2.55f, true, new Vector2(2.4f, 1.3f));
                    Prop("Office safe", new Vector2(5.35f, -.5f), "office_safe", 2.9f, 2.35f, true, new Vector2(2.05f, 1.65f));
                    Prop("Office file boxes", new Vector2(-5.55f, 3f), "office_files", 2.65f, 2.2f, true, new Vector2(1.9f, 1.2f));
                    Prop("Safe room plan", new Vector2(-5.35f, -.45f), "safe_blueprint", 3.15f, 1.9f, false, Vector2.zero);
                    Prop("Manager side table", new Vector2(-5.4f, -3.35f), "office_desk", 2.45f, 1.55f, true, new Vector2(1.65f, .75f));
                    break;
                case "SecurityRoom":
                    Prop("CCTV monitors", new Vector2(-.5f, 3.45f), "security_monitors", 7.1f, 2.65f, true, new Vector2(6.2f, .9f));
                    Prop("Security desk", new Vector2(-.5f, .55f), "security_console", 6.35f, 2.65f, true, new Vector2(5.5f, 1.1f));
                    Prop("Server rack west", new Vector2(-6f, -.4f), "security_rack", 2.4f, 3.1f, true, new Vector2(1.65f, 2.15f));
                    Prop("Server rack east", new Vector2(5.9f, -.4f), "security_rack", 2.4f, 3.1f, true, new Vector2(1.65f, 2.15f));
                    Prop("Operator chair", new Vector2(-2.6f, -2.9f), "staff_table", 1.45f, 1.4f, true, new Vector2(.85f, .78f));
                    Prop("Cable equipment", new Vector2(4.8f, -3.75f), "security_rack", 2.35f, 1.8f, true, new Vector2(1.6f, 1.1f));
                    break;
                case "FreezerRoom":
                    Prop("Cold storage rack west", new Vector2(-4.55f, 3.15f), "freezer_rack", 6.25f, 2.55f, true, new Vector2(5.2f, .95f));
                    Prop("Cold storage rack east", new Vector2(4.25f, 3.15f), "freezer_rack", 6.25f, 2.55f, true, new Vector2(5.2f, .95f));
                    Prop("Chest freezer west", new Vector2(-4.75f, -.55f), "freezer_chest", 3.05f, 2.25f, true, new Vector2(2.4f, 1.4f));
                    Prop("Chest freezer center", new Vector2(0f, -.55f), "freezer_chest", 3.05f, 2.25f, true, new Vector2(2.4f, 1.4f));
                    Prop("Chest freezer east", new Vector2(4.75f, -.55f), "freezer_chest", 3.05f, 2.25f, true, new Vector2(2.4f, 1.4f));
                    Prop("Ice crate", new Vector2(-5.45f, -3.7f), "freezer_chest", 1.9f, 1.5f, true, new Vector2(1.35f, .85f));
                    Prop("Cold storage boxes", new Vector2(5.35f, -3.65f), "freezer_rack", 2.4f, 1.65f, true, new Vector2(1.7f, .85f));
                    break;
                case "SafeRoom":
                    Prop("Safe room lockers", new Vector2(-5.1f, 3.25f), "safe_lockers", 4.1f, 2.55f, true, new Vector2(3.25f, 1f));
                    Prop("Escape plans", new Vector2(-1.5f, 3.2f), "safe_blueprint", 3.2f, 1.9f, false, Vector2.zero);
                    Prop("Emergency locker", new Vector2(5.2f, 3.15f), "safe_vault", 2.8f, 2.85f, true, new Vector2(2.05f, 1.95f));
                    Prop("Safe room desk", new Vector2(4.9f, -3.15f), "safe_desk", 3.3f, 2.3f, true, new Vector2(2.4f, 1.1f));
                    Prop("Emergency flashlight", new Vector2(-5.4f, -.8f), "safe_flashlight", 1.75f, 1.65f, false, Vector2.zero);
                    Prop("Safe room supplies", new Vector2(-5.3f, -3.65f), "safe_lockers", 2.7f, 1.7f, true, new Vector2(2f, .8f));
                    break;
            }
            var sign = new GameObject(scene + " room sign"); sign.transform.position = new Vector3(0, 5.35f, -.1f);
            var text = sign.AddComponent<TextMesh>(); text.text = scene.Replace("Room", " Room").ToUpperInvariant();
            text.anchor = TextAnchor.MiddleCenter; text.alignment = TextAlignment.Center; text.characterSize = .12f; text.fontSize = 34; text.color = new Color(.9f, .84f, .7f);
        }

        static void BuildSafeZone()
        {
            var inventory = GameManager.Instance ? GameManager.Instance.PlayerInventory : null;
            var cashier = Object.FindAnyObjectByType<CashierAI>();
            var card = new GameObject("Key Card"); card.transform.position = new Vector2(1f, -.6f);
            var renderer = card.AddComponent<SpriteRenderer>(); renderer.sprite = ArtSprites.Get("safe_exit_card", 64, true); renderer.sortingOrder = 12;
            card.AddComponent<YSort>().baseOrder = 12;
            var collider = card.AddComponent<BoxCollider2D>(); collider.size = new Vector2(.7f, .7f);
            var pickup = card.AddComponent<KeyCardPickup>(); pickup.inventory = inventory; card.AddComponent<PickupBob>(); card.SetActive(false);
            var zone = new GameObject("Safe zone"); zone.transform.position = new Vector2(0f, -.5f);
            var zoneCollider = zone.AddComponent<BoxCollider2D>(); zoneCollider.size = new Vector2(4.5f, 3f); zoneCollider.isTrigger = true;
            var safe = zone.AddComponent<SafeZone>(); safe.timer = GameManager.Instance ? GameManager.Instance.Timer : null; safe.cashier = cashier; safe.keyCard = pickup;
        }

        static void AddReturnDoor(string roomScene)
        {
            Vector2 mainSpawn = roomScene switch
            {
                "StorageRoom" => new Vector2(-14f, 7.2f),
                "StaffRoom" => new Vector2(-7f, 7.2f),
                "ManagersOffice" => new Vector2(0f, 7.2f),
                "SecurityRoom" => new Vector2(7f, 7.2f),
                "FreezerRoom" => new Vector2(14f, 7.2f),
                "SafeRoom" => new Vector2(16.5f, 0f),
                _ => new Vector2(0f, -8f)
            };
            var door = new GameObject("Return to supermarket"); door.transform.position = new Vector2(0f, -5.45f);
            var renderer = door.AddComponent<SpriteRenderer>(); renderer.sprite = ArtSprites.Get("door_employee_new", 64, true);
            renderer.spriteSortPoint = SpriteSortPoint.Pivot; renderer.sortingOrder = 8; door.AddComponent<YSort>().baseOrder = 8;
            door.layer = 2;
            var box = door.AddComponent<BoxCollider2D>(); box.size = new Vector2(.95f, .35f);
            var portal = door.AddComponent<RoomSceneDoor>(); portal.destinationScene = "MainSupermarket"; portal.destinationSpawn = mainSpawn;
            portal.destinationLabel = "Supermarket";
        }

        static void AddCeilingLight(Color color)
        {
            var lightObject = new GameObject("Room ceiling light"); lightObject.transform.position = Vector3.zero;
            var light = lightObject.AddComponent<Light2D>(); light.lightType = Light2D.LightType.Point;
            light.color = color; light.intensity = .75f; light.pointLightOuterRadius = 8f; light.shadowsEnabled = true;
            if (GameManager.Instance && GameManager.Instance.State == GameState.Night) light.intensity = .34f;
        }

        static void Prop(string name, Vector2 position, string artName, float width, float height, bool solid, Vector2 colliderSize)
        {
            var obj = new GameObject(name); obj.transform.position = position;
            var sprite = obj.AddComponent<SpriteRenderer>(); sprite.sprite = ArtSprites.Get(artName, 64, true);
            if (!sprite.sprite) sprite.sprite = PixelArtFactory.Prop(name);
            sprite.spriteSortPoint = SpriteSortPoint.Pivot; sprite.sortingOrder = 2;
            const float roomPropScale = 1.18f;
            float scale = Mathf.Min(width * roomPropScale / Mathf.Max(.01f, sprite.sprite.bounds.size.x), height * roomPropScale / Mathf.Max(.01f, sprite.sprite.bounds.size.y));
            obj.transform.localScale = new Vector3(scale, scale, 1f);
            obj.AddComponent<YSort>().baseOrder = 2;
            if (solid)
            {
                obj.layer = 2;
                var box = obj.AddComponent<BoxCollider2D>();
                box.size = colliderSize * roomPropScale / scale;
            }
        }

        static void PlaceSprite(GameObject obj, Sprite art, float width, float height, int order, bool solid, Vector2 colliderWorldSize)
        {
            var renderer = obj.AddComponent<SpriteRenderer>(); renderer.sprite = art ? art : PixelArtFactory.Prop("Back wall");
            renderer.spriteSortPoint = SpriteSortPoint.Pivot; renderer.sortingOrder = order;
            float scale = Mathf.Min(width / Mathf.Max(.01f, renderer.sprite.bounds.size.x), height / Mathf.Max(.01f, renderer.sprite.bounds.size.y));
            obj.transform.localScale = new Vector3(scale, scale, 1f);
            if (solid)
            {
                obj.layer = 2;
                var box = obj.AddComponent<BoxCollider2D>(); box.size = colliderWorldSize / scale;
                obj.AddComponent<ShadowCaster2D>();
            }
        }
    }
}
