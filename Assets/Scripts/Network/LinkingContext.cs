using System.Collections.Generic;
using UnityEngine;

namespace Lab7
{
    public class LinkingContext
    {
        readonly Dictionary<int, GameObject> m_objects = new Dictionary<int, GameObject>();
        int m_nextId = 1;

        public int Register(GameObject go)
        {
            int id = m_nextId++;
            m_objects[id] = go;
            return id;
        }

        public void Register(GameObject go, int id)
        {
            m_objects[id] = go;
        }

        public GameObject Find(int id)
        {
            GameObject go;
            return m_objects.TryGetValue(id, out go) ? go : null;
        }

        public void Unregister(int id)
        {
            m_objects.Remove(id);
        }


        public int Count { get { return m_objects.Count; } }
        public IEnumerable<int> Ids { get { return m_objects.Keys; } }
    }
}
