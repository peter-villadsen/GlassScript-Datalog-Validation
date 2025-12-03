using System.Collections.Generic;

namespace GlassScript.Language.Analysis
{
    /// <summary>
    /// Abstraction for executing Datalog programs with different engines.
    /// </summary>
    public interface IDatalogEngine
    {
        /// <summary>
        /// Gets the dialect this engine supports.
        /// </summary>
        DatalogDialect Dialect { get; }
        
        /// <summary>
        /// Executes a Datalog program and returns the results.
        /// </summary>
        /// <param name="program">Complete Datalog program including facts and rules</param>
        /// <returns>Results organized by relation name</returns>
        DatalogResults Execute(string program);
        
        /// <summary>
        /// Checks if this engine is available on the current system.
        /// </summary>
        bool IsAvailable();
        
        /// <summary>
        /// Gets a human-readable description of how to install/setup this engine.
        /// </summary>
        string GetInstallationInstructions();
    }
    
    /// <summary>
    /// Results from executing a Datalog program.
    /// </summary>
    public class DatalogResults
    {
        private readonly Dictionary<string, List<string[]>> _relations = new Dictionary<string, List<string[]>>();
        
        /// <summary>
        /// Adds a tuple to a relation.
        /// </summary>
        public void AddTuple(string relationName, params string[] values)
        {
            if (!_relations.ContainsKey(relationName))
            {
                _relations[relationName] = new List<string[]>();
            }
            _relations[relationName].Add(values);
        }
        
        /// <summary>
        /// Gets all tuples for a specific relation.
        /// </summary>
        public IEnumerable<string[]> GetTuples(string relationName)
        {
            if (_relations.ContainsKey(relationName))
            {
                return _relations[relationName];
            }
            return new List<string[]>();
        }
        
        /// <summary>
        /// Gets all relation names that have results.
        /// </summary>
        public IEnumerable<string> GetRelationNames()
        {
            return _relations.Keys;
        }
        
        /// <summary>
        /// Checks if a relation has any tuples.
        /// </summary>
        public bool HasRelation(string relationName)
        {
            return _relations.ContainsKey(relationName) && _relations[relationName].Count > 0;
        }
        
        /// <summary>
        /// Gets the count of tuples in a relation.
        /// </summary>
        public int GetCount(string relationName)
        {
            return _relations.ContainsKey(relationName) ? _relations[relationName].Count : 0;
        }
    }
}
