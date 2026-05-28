//using System;
using System.Collections;
using System.Collections.Generic;
using Unity.AI.Navigation;
using Unity.Hierarchy;
using Unity.VisualScripting;
using UnityEditor;
using UnityEditor.Overlays;
using UnityEngine;

public class DungeonGenerator : MonoBehaviour
{

    [SerializeField] private RectInt dungeonBounds = new();

    [SerializeField] private List<RectInt> toDo = new();
    [SerializeField] private List<RectInt> generatedRooms = new();
    [SerializeField] private List<RectInt> doors = new();
    [SerializeField] private List<RectInt> roomsToRemove = new();

    [Header("Room generation")]
    [Range(10,100)]
    [SerializeField] private int minRoomSize;

    [Range(20, 120)]
    [SerializeField] private int MaxRoomSize;
    [SerializeField] private int roomOverlap;

    private bool widthSplit;

    [Header("Door generation")]
    [SerializeField] private int doorWidth;

    [Header("Removing rooms")]
    [SerializeField] private int removeRoomAmount;

    [Header("Assets")]  
    [SerializeField] private NavMeshSurface navMeshSurface;

    [SerializeField] private GameObject player;

    [SerializeField] private GameObject wall;
    [SerializeField] private GameObject floor;

    [SerializeField] private Transform wallParent;
    [SerializeField] private Transform floorParent;

    [SerializeField] GameObject[] tileArray;    

    [SerializeField] private Vector3[] directions;

    private int[,] _tileMap;

    private Graph<Vector3> graph;

    private void Start()
    {                
        graph = new Graph<Vector3>();
        toDo.Add(dungeonBounds);        
        StartGenerate();
    }

    private void OnValidate()
    {
        if (minRoomSize > MaxRoomSize - 10) MaxRoomSize = minRoomSize + 10;
    }

    private void Update()
    {
        // Lets you quit out
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            StopAllCoroutines();
            StartGenerate();
            DestroyChilderen(wallParent);
            DestroyChilderen(floorParent);

            navMeshSurface.RemoveData();            
        }

    }



    //[ContextMenu("Generate Dungeon")]
    public void StartGenerate()
    {
        player.SetActive(false);

        toDo.Clear();
        generatedRooms.Clear();
        doors.Clear();

        graph.Clear();
        DebugDrawingBatcher.GetInstance().ClearAllBatchedCalls();

        toDo.Add(dungeonBounds);        
        StartCoroutine(GenerateDungeon());
    }



    public IEnumerator GenerateDungeon()
    {        
        yield return new WaitUntil(SpacePress);
        while (toDo.Count > 0)
        {            
            RectInt newRoom = toDo[0];
            RectInt newOtherRoom = toDo[0];

            // Desides along witch axes it should be split
            if (toDo[0].width > MaxRoomSize && toDo[0].height < MaxRoomSize)
                widthSplit = true;
            else if (toDo[0].height > MaxRoomSize && toDo[0].width < MaxRoomSize)
                widthSplit = false;

            if (widthSplit)
            {                
                int randomRoomSize = Random.Range(minRoomSize, newRoom.width - minRoomSize);

                // New room changes
                newRoom.width = randomRoomSize;

                // Other new room changes
                newOtherRoom.xMin = newRoom.width + newRoom.xMin;
                newOtherRoom.width = toDo[0].width - newRoom.width;

                newRoom.width += roomOverlap;
            }
            else
            {
                int randomRoomSize = Random.Range(minRoomSize, newRoom.height - minRoomSize);

                // New room changes
                newRoom.height = randomRoomSize;


                // Other new room changes
                newOtherRoom.yMin = newRoom.height + newRoom.yMin;
                newOtherRoom.height = toDo[0].height - newRoom.height;

                newRoom.height += roomOverlap;
            }          

            generatedRooms.Add(newOtherRoom);
            generatedRooms.Add(newRoom);

            toDo.Remove(toDo[0]);

            foreach (var ro in generatedRooms)
            {
                if (ro.width > MaxRoomSize || ro.height > MaxRoomSize)
                {
                    toDo.Insert(0, ro);
                }
            }
            foreach (var ro in toDo)
            {
                generatedRooms.Remove(ro);
            }

            widthSplit = !widthSplit;

            yield return new WaitForSeconds(0.05f);
        }

        foreach (var ro in generatedRooms)
        {
            graph.AddNode(GetRoomCenter(ro));
        }

        Debug.Log("Rooms: " + generatedRooms.Count);

        yield return new WaitUntil(SpacePress);
        StartCoroutine(GenerateDoors());
    }

    public IEnumerator GenerateDoors()
    {
        // Checks the overlap between all rooms
        for (int i = 0; i < generatedRooms.Count; i++)
        {
            for (int j = i + 1; j < generatedRooms.Count; j++)
            {
                Vector3 iRoomCenter = GetRoomCenter(generatedRooms[i]);
                Vector3 jRoomCenter = GetRoomCenter(generatedRooms[j]);

                if (!AlgorithmsUtils.Intersects(generatedRooms[i], generatedRooms[j])) continue;
                RectInt door = AlgorithmsUtils.Intersect(generatedRooms[i], generatedRooms[j]);
                

                if (door.width <= doorWidth + (roomOverlap * 2) && door.height <= doorWidth + (roomOverlap * 2))    continue;     // Checks if the intersect is to small to add a door
                                        
                Vector3 doorCenter = new();
                // Decides in which direction the door is
                if (door.width == roomOverlap)
                {
                    int min = door.yMin + roomOverlap;
                    int max = door.yMax - roomOverlap - doorWidth;      // Need to do -doorWidth, because the door spawns from the min
                    int randomDoorSpawn = Random.Range(min, max);       // Gets a valid random spawn not overlapping with any corners

                    door.yMin = (randomDoorSpawn);
                    door.height = doorWidth;

                    doorCenter = new Vector3(
                        door.xMin + (roomOverlap / 2),
                        0,
                        door.yMin + (doorWidth / 2)
                    );
                }
                if (door.height == roomOverlap)
                {
                    int min = door.xMin + roomOverlap;
                    int max = door.xMax - roomOverlap - doorWidth;      // Need to do -doorWidth, because the door spawns from the min
                    int randomDoorSpawn = Random.Range(min, max);       // Gets a valid random spawn not overlapping with any corners

                    door.xMin = (randomDoorSpawn);
                    door.width = doorWidth;

                    doorCenter = new Vector3(
                        door.xMin + (doorWidth / 2),
                        0,
                        door.yMin + (roomOverlap / 2)
                    );
                }

                doors.Add(door);

                graph.AddNode(doorCenter);

                graph.AddEdge(iRoomCenter, doorCenter);
                graph.AddEdge(jRoomCenter, doorCenter);

                yield return new WaitForSeconds(0.05f);
                              
            }
        }

        Debug.Log("Doors: " + doors.Count);

        yield return new WaitUntil(SpacePress);
        StartCoroutine(GenerateConections());
    }

    public IEnumerator GenerateConections()
    {
        int randomStartPoint = Random.Range(0, graph.GetNodes().Count);
        Vector3 startNode = graph.GetNodes().ToArray()[randomStartPoint];
        bool connected = graph.BFS(startNode);

        foreach (var node in graph.GetVisited())
        {
            foreach (var edge in graph.GetNeighbors(node))
            {
                DebugDrawingBatcher.GetInstance().BatchCall(
                    () => Debug.DrawLine(node, edge, color: Color.red)
                );
                yield return new WaitForSeconds(0.01f);
            }
        }         
        Debug.Log("Connected: " + connected);
        yield return new WaitUntil(SpacePress);
        GenerateTileMap();
    }

    public void GenerateTileMap()
    {
        RectInt bounds = dungeonBounds;
        var rooms = dungeonBounds;
        int[,] tileMap = new int[bounds.height, bounds.width];
        int rows = tileMap.GetLength(0);
        int cols = tileMap.GetLength(1);



        // Fill the map with empty spaces
        AlgorithmsUtils.FillRectangle(tileMap, bounds, 0);


        // Draw the rooms
        foreach (var room in generatedRooms)
        {
            AlgorithmsUtils.FillRectangleOutline(tileMap, room, 1);
        }


        // Draw the doors
        foreach (var door in doors)
        {
            for (int i = 0; i < doorWidth; i++)
            {
                if (door.width == doorWidth)
                    tileMap[door.y, door.x + i] = 0;
                else
                    tileMap[door.y + i, door.x] = 0;
            }
        }

        _tileMap = tileMap;
        
        StartCoroutine(SpawnWalls());
    }

    private IEnumerator SpawnWalls()
    {
        float timer = 0;        

        int rows = _tileMap.GetLength(0);
        int cols = _tileMap.GetLength(1);

        for (int i = 0; i < rows - 1; i++)
        {
            for (int j = 0; j < cols - 1; j++)
            {
                // Assign all the edges
                int bottomRight = _tileMap[i, j + 1];
                int topRight = _tileMap[i + 1, j + 1];
                int topLeft = _tileMap[i + 1, j];
                int bottomLeft = _tileMap[i, j];

                var id = (bottomRight) + (2 * topRight) + (4 * topLeft) + (8 * bottomLeft);

                Vector3 spawnPoint = new Vector3(j + 1, 0, i + 1);
                RectInt range = new RectInt(j, i, 2, 2);

                float waitTime = 0.005f;

                AlgorithmsUtils.DebugRectInt(range, Color.yellow, waitTime);

                if (timer % 10 == 0)
                    yield return new WaitForSeconds(waitTime);

                // Spawn wall
                if (id == 0) continue;
                
                var tile = tileArray[id];

                var wall = Instantiate(tile, spawnPoint, Quaternion.identity, wallParent);
                timer += 1;
            }
        }
        yield return new WaitForSeconds(0.05f);
        yield return new WaitUntil(SpacePress);
        StartCoroutine(SpawnFloor());
    }

    private IEnumerator SpawnFloor()
    {
        float timer = 0;
        
        RectInt start = doors[0];
        Vector3 startPoint = new Vector3(start.x + 0.5f, 0, start.y + 0.5f);

        Queue<Vector3> toDo = new();
        List<Vector3> visited = new();

        toDo.Enqueue(startPoint);
        visited.Add(startPoint);

        while (toDo.Count > 0)
        {
            var currentPoint = toDo.Dequeue();
            visited.Add(currentPoint);

            Instantiate(floor, currentPoint, Quaternion.identity, floorParent);
            if (timer % 10 == 0)
                yield return new WaitForSeconds(0.005f);

            foreach (var direction in directions)
            {
                // Re-allignes the floors to the _tileMap
                float nextXF = currentPoint.x + direction.x - 0.5f;
                float nextYF = currentPoint.z + direction.z - 0.5f;
                int nextX = (int)nextXF;
                int nextY = (int)nextYF;

                if (!visited.Contains(currentPoint + direction)
                    && _tileMap[nextY, nextX] == 0)
                {
                    toDo.Enqueue(currentPoint + direction);
                    visited.Add(currentPoint + direction);
                }
            }
            timer += 1;
        }
        yield return new WaitForSeconds(0.05f);
        yield return new WaitUntil(SpacePress);
        BakeNavMesh();
        Debug.Log("End");
    }
    
    private void BakeNavMesh()
    {
        navMeshSurface.BuildNavMesh();

        // Spawn the player
        player.transform.position = GetRoomCenter(generatedRooms[0]);   
        player.SetActive(true);        
    }



    // I don't remove rooms
    public IEnumerator RemoveSmallRooms()
    {
        foreach (var room in generatedRooms)
        {
            yield return new WaitUntil(SpacePress);

            int roomSize = room.x + room.y;
            if (roomsToRemove.Count == 0)
            {
                roomsToRemove.Add(room);
                continue;
            }
            else
            {
                for (int i = 0; i < roomsToRemove.Count; i++) 
                {
                    RectInt ro = roomsToRemove[i];
                    int roSize = ro.x + ro.y;
                    if (roomSize < roSize) 
                        roomsToRemove.Insert(i, room);
                }
            }            
        }

        for (int i = roomsToRemove.Count; i > removeRoomAmount; i--) 
            roomsToRemove.RemoveAt(i);

        // Remove the rooms that are left from generated rooms and remove the nodes and edges
    }

    private Vector3 GetRoomCenter(RectInt ro)
    {
        return new Vector3(
            ro.xMin + (ro.width / 2),
            0,
            ro.yMin + (ro.height / 2)
        );
    }

    private void DestroyChilderen(Transform parent)
    {
        if (parent.childCount == 0) return;
        foreach (Transform child in parent)
        {
            Destroy(child.gameObject);
        }
    }

    public bool SpacePress()
    {
        if (Input.GetKeyDown(KeyCode.Space))
            return true;
        else
            return false;
    }

    private void OnDrawGizmos()
    {
        foreach (var ro in generatedRooms)
        {
            AlgorithmsUtils.DebugRectInt(ro, Color.blue);
            RectInt innerRoom = new RectInt(ro.x + 1, ro.y + 1, ro.width - 2, ro.height - 2);
            AlgorithmsUtils.DebugRectInt(innerRoom, Color.blue);
        } 
        foreach (var ro in toDo)
        {
            AlgorithmsUtils.DebugRectInt(ro, Color.red);
            RectInt innerRoom = new RectInt(ro.x + 1, ro.y + 1, ro.width - 2, ro.height - 2);
            AlgorithmsUtils.DebugRectInt(innerRoom, Color.red);
        }
        foreach (var door in doors) AlgorithmsUtils.DebugRectInt(door, Color.green);        
    }

}