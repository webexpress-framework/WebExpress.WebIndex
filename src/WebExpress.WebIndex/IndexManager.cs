using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using WebExpress.WebIndex.Term;
using WebExpress.WebIndex.Term.Pipeline;
using WebExpress.WebIndex.Wql;
using WebExpress.WebIndex.Wql.Function;
using WebExpress.WebIndex.Wql.History;
using WebExpress.WebIndex.Wql.Predicate;
using WebExpress.WebIndex.Wql.Ranking;

[assembly: InternalsVisibleTo("WebExpress.WebIndex.Test")]

namespace WebExpress.WebIndex
{
    /// <summary>
    /// Provides the primary entry point for CRUD operations on index documents and
    /// for registering WQL functions and token processing pipeline stages.
    /// Ensures thread-safe access to documents and robust async operations.
    /// </summary>
    public abstract class IndexManager : IDisposable
    {
        private readonly HashSet<Type> _wqlFunctions = [];
        private readonly Dictionary<(Type Item, string Name), object> _wqlPredicates = [];

        // per item type the sources of attributes a new parser receives, each a
        // Func<IEnumerable<IWqlAttribute<TIndexItem>>> of the key's item type, asked anew for
        // every parser since the attributes they answer may change while the host runs
        private readonly List<(Type Item, Delegate Source)> _wqlAttributeSources = [];

        // per item type the provider of the former values, an IWqlHistoryProvider<TIndexItem> of
        // the key's item type
        private readonly Dictionary<Type, object> _wqlHistories = [];
        private readonly Dictionary<Type, string> _wqlTextPredicates = [];
        private readonly Dictionary<Type, object> _wqlRankings = [];

        // per item type the registrations a new parser receives, built once from the registered
        // functions and predicates and dropped when one of them changes, so a parse pays no
        // reflection; holds Action<WqlParser<TIndexItem>> of the key's item type
        private readonly Dictionary<Type, Delegate> _wqlParserSetups = [];
        private readonly Dictionary<Type, IIndexDocument> _documents = [];
        private readonly Lock _syncDocs = new();
        private readonly Lock _syncWql = new();
        private bool _disposed;

        /// <summary>
        /// Raised when a schema change requires migration.
        /// </summary>
        public event EventHandler<IndexSchemaMigrationEventArgs> SchemaChanged;

        /// <summary>
        /// Raised after an item was inserted, updated or deleted, or a document was cleared. A
        /// bulk re-index raises nothing: it rebuilds a copy from its source, which every copy
        /// does on its own.
        /// </summary>
        public event EventHandler<IndexChangedEventArgs> Changed;

        /// <summary>
        /// Gets a snapshot of the item types that have a registered document.
        /// </summary>
        public IEnumerable<Type> DocumentTypes
        {
            get
            {
                lock (_syncDocs)
                {
                    return [.. _documents.Keys];
                }
            }
        }

        /// <summary>
        /// Gets a snapshot enumeration of the registered WQL functions.
        /// </summary>
        public IEnumerable<Type> WqlFunctions
        {
            get
            {
                lock (_syncWql)
                {
                    return [.. _wqlFunctions];
                }
            }
        }

        /// <summary>
        /// Gets the index context.
        /// </summary>
        public IIndexContext Context { get; private set; }

        /// <summary>
        /// Gets the token analyzer instance used for token processing.
        /// </summary>
        protected IndexTokenAnalyzer TokenAnalyzer { get; private set; }

        /// <summary>
        /// Initializes a new instance of the IndexManager class.
        /// </summary>
        protected IndexManager()
        {
        }

        /// <summary>
        /// Initializes the manager with the provided context and prepares directories and analyzers.
        /// </summary>
        /// <param name="context">The index context to use for file paths and configuration.</param>
        /// <exception cref="ArgumentNullException">Thrown when context or its IndexDirectory is not provided.</exception>
        protected void Initialization(IIndexContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            if (string.IsNullOrWhiteSpace(context.IndexDirectory))
            {
                throw new ArgumentNullException(nameof(context), "Index directory must be provided.");
            }

            Context = context;

            if (!Directory.Exists(Context.IndexDirectory))
            {
                Directory.CreateDirectory(Context.IndexDirectory);
            }

            TokenAnalyzer = new IndexTokenAnalyzer(context);
        }

        /// <summary>
        /// Registers a token processing pipeline stage.
        /// </summary>
        /// <param name="pipeStage">The pipe stage to register.</param>
        public void RegisterPipeState(IIndexPipeStage pipeStage)
        {
            if (pipeStage is null)
            {
                return;
            }

            if (TokenAnalyzer is null)
            {
                return;
            }

            TokenAnalyzer.Register(pipeStage);
        }

        /// <summary>
        /// Removes a token processing pipeline stage.
        /// </summary>
        /// <param name="pipeStage">The pipe stage to remove.</param>
        public void RemovePipeState(IIndexPipeStage pipeStage)
        {
            if (pipeStage is null)
            {
                return;
            }

            if (TokenAnalyzer is null)
            {
                return;
            }

            TokenAnalyzer.Remove(pipeStage);
        }

        /// <summary>
        /// Registers a WQL function type for later use in the parser.
        /// </summary>
        /// <typeparam name="TFunction">The WQL function type implementing IWqlExpressionNodeFilterFunction.</typeparam>
        public void RegisterWqlFunction<TFunction>()
            where TFunction : IWqlExpressionNodeFilterFunction, new()
        {
            RegisterWqlFunction(typeof(TFunction));
        }

        /// <summary>
        /// Registers a WQL function type for later use in the parser. A closed type, such as
        /// <c>MyFunction&lt;Issue&gt;</c>, serves the statements over its item type; an open
        /// generic type of one type parameter, the item type, such as <c>typeof(MyFunction&lt;&gt;)</c>,
        /// is closed with the item type of every parser and so serves the statements over
        /// every item type its constraints admit.
        /// </summary>
        /// <param name="functionType">
        /// The function type: a class implementing <see cref="IWqlExpressionNodeFilterFunction"/>
        /// with a public parameterless constructor, or the generic definition of one.
        /// </param>
        /// <exception cref="ArgumentException">The type is no such function.</exception>
        /// <exception cref="InvalidOperationException">A predicate carries the name of the function.</exception>
        public void RegisterWqlFunction(Type functionType)
        {
            ArgumentNullException.ThrowIfNull(functionType);

            // an open definition is judged as it stands: its constraints may name interfaces of
            // the application's item types (where TIndexItem : IIndexItem, IHasTeam) that no
            // stand-in item satisfies, and such a function is still registered
            if ((functionType.IsGenericTypeDefinition && functionType.GetGenericArguments().Length != 1)
                || functionType.IsAbstract || !typeof(IWqlExpressionNodeFilterFunction).IsAssignableFrom(functionType)
                || functionType.GetConstructor(Type.EmptyTypes) is null)
            {
                throw new ArgumentException($"The type '{functionType}' is no WQL function with a public parameterless constructor.", nameof(functionType));
            }

            // the name is read from an instance: of the closed type, of the definition closed
            // with a stand-in item where its constraints admit one, else per item type below
            var probe = functionType.IsGenericTypeDefinition
                ? CloseWqlFunction(functionType, typeof(WqlFunctionProbe))
                : functionType;
            var name = WqlFunctionName(probe);

            lock (_syncWql)
            {
                // a predicate of the name would hide the function from every condition; a
                // function the stand-in cannot close is asked under the item type of each predicate
                if (probe is not null
                    ? _wqlPredicates.Keys.Any(x => x.Name == name)
                    : _wqlPredicates.Keys.Any(x => WqlFunctionName(CloseWqlFunction(functionType, x.Item)) == x.Name))
                {
                    throw new InvalidOperationException($"The WQL function '{name}' cannot be registered because a predicate of that name exists.");
                }

                _wqlFunctions.Add(functionType);
                _wqlParserSetups.Clear();
            }
        }

        /// <summary>
        /// Registers a WQL predicate for the statements over one item type: a function that stands
        /// for a whole condition, such as within("SD-12"), and may bind state computed ahead. A
        /// predicate of a name that is taken replaces the old one.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type the predicate filters.</typeparam>
        /// <param name="predicate">The predicate.</param>
        /// <exception cref="ArgumentException">The name cannot be called, or a function carries it.</exception>
        public void RegisterWqlPredicate<TIndexItem>(IWqlPredicate<TIndexItem> predicate)
            where TIndexItem : IIndexItem
        {
            ArgumentNullException.ThrowIfNull(predicate);
            ArgumentException.ThrowIfNullOrWhiteSpace(predicate.Name);

            // the parser knows the rules for a name and the functions it would collide with, the
            // built-in ones included; a refused predicate fails here rather than on every parse
            CreateWqlParser<TIndexItem>().RegisterPredicate(predicate);

            lock (_syncWql)
            {
                _wqlPredicates[(typeof(TIndexItem), predicate.Name.ToLowerInvariant())] = predicate;
                _wqlParserSetups.Remove(typeof(TIndexItem));
            }
        }

        /// <summary>
        /// Unregisters a WQL predicate of an item type.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type the predicate filters.</typeparam>
        /// <param name="name">The name of the predicate.</param>
        public void RemoveWqlPredicate<TIndexItem>(string name)
            where TIndexItem : IIndexItem
        {
            lock (_syncWql)
            {
                _wqlPredicates.Remove((typeof(TIndexItem), name?.ToLowerInvariant() ?? ""));
                _wqlParserSetups.Remove(typeof(TIndexItem));
            }
        }

        /// <summary>
        /// Registers a source of WQL attributes for the statements over one item type: values
        /// the application computes for an item, such as fields it stores apart from the item.
        /// The source is asked for its attributes whenever a parser is created, so it answers
        /// the attributes of the moment; an attribute it answers that a parser refuses (a name
        /// no statement can write) is left out.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type the attributes belong to.</typeparam>
        /// <param name="source">The source of the attributes.</param>
        public void RegisterWqlAttributes<TIndexItem>(Func<IEnumerable<IWqlAttribute<TIndexItem>>> source)
            where TIndexItem : IIndexItem
        {
            ArgumentNullException.ThrowIfNull(source);

            lock (_syncWql)
            {
                if (!_wqlAttributeSources.Contains((typeof(TIndexItem), source)))
                {
                    _wqlAttributeSources.Add((typeof(TIndexItem), source));
                }

                _wqlParserSetups.Remove(typeof(TIndexItem));
            }
        }

        /// <summary>
        /// Unregisters a source of WQL attributes of an item type.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type the attributes belong to.</typeparam>
        /// <param name="source">The source given to <see cref="RegisterWqlAttributes{TIndexItem}"/>.</param>
        public void RemoveWqlAttributes<TIndexItem>(Func<IEnumerable<IWqlAttribute<TIndexItem>>> source)
            where TIndexItem : IIndexItem
        {
            lock (_syncWql)
            {
                _wqlAttributeSources.Remove((typeof(TIndexItem), source));
                _wqlParserSetups.Remove(typeof(TIndexItem));
            }
        }

        /// <summary>
        /// Registers what answers the conditions on former values (<c>was</c>, <c>changed</c>) of
        /// the statements over one item type. An item type has one history, so a provider replaces
        /// the one registered before.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type whose history is answered.</typeparam>
        /// <param name="provider">The provider.</param>
        public void RegisterWqlHistory<TIndexItem>(IWqlHistoryProvider<TIndexItem> provider)
            where TIndexItem : IIndexItem
        {
            ArgumentNullException.ThrowIfNull(provider);

            lock (_syncWql)
            {
                _wqlHistories[typeof(TIndexItem)] = provider;
                _wqlParserSetups.Remove(typeof(TIndexItem));
            }
        }

        /// <summary>
        /// Unregisters the provider of the former values of an item type.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type.</typeparam>
        public void RemoveWqlHistory<TIndexItem>()
            where TIndexItem : IIndexItem
        {
            lock (_syncWql)
            {
                _wqlHistories.Remove(typeof(TIndexItem));
                _wqlParserSetups.Remove(typeof(TIndexItem));
            }
        }

        /// <summary>
        /// Names the predicate a text operator without an attribute calls in the statements over
        /// one item type: with fulltext, <c>~ "server"</c> is <c>fulltext("server")</c>. Without
        /// one, such a statement is refused.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type the predicate filters.</typeparam>
        /// <param name="name">The name of a predicate given to <see cref="RegisterWqlPredicate{TIndexItem}"/>.</param>
        public void RegisterWqlTextPredicate<TIndexItem>(string name)
            where TIndexItem : IIndexItem
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);

            lock (_syncWql)
            {
                _wqlTextPredicates[typeof(TIndexItem)] = name;
                _wqlParserSetups.Remove(typeof(TIndexItem));
            }
        }

        /// <summary>
        /// Withdraws the short form of the text predicate of an item type; the predicate itself
        /// stays registered.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type.</typeparam>
        public void RemoveWqlTextPredicate<TIndexItem>()
            where TIndexItem : IIndexItem
        {
            lock (_syncWql)
            {
                _wqlTextPredicates.Remove(typeof(TIndexItem));
                _wqlParserSetups.Remove(typeof(TIndexItem));
            }
        }

        /// <summary>
        /// Registers the ranking of the statements over one item type, which orders the items by
        /// how well they answer the statement. An item type has one ranking, so a ranking replaces
        /// the one registered before.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type the ranking orders.</typeparam>
        /// <param name="ranking">The ranking.</param>
        public void RegisterWqlRanking<TIndexItem>(IWqlRanking<TIndexItem> ranking)
            where TIndexItem : IIndexItem
        {
            ArgumentNullException.ThrowIfNull(ranking);

            lock (_syncWql)
            {
                _wqlRankings[typeof(TIndexItem)] = ranking;
                _wqlParserSetups.Remove(typeof(TIndexItem));
            }
        }

        /// <summary>
        /// Unregisters the ranking of an item type.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type.</typeparam>
        public void RemoveWqlRanking<TIndexItem>()
            where TIndexItem : IIndexItem
        {
            lock (_syncWql)
            {
                _wqlRankings.Remove(typeof(TIndexItem));
                _wqlParserSetups.Remove(typeof(TIndexItem));
            }
        }

        /// <summary>
        /// Creates a parser that knows the registered functions, predicates and attributes of the
        /// item type, so a statement given as text may use them.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type of the statement.</typeparam>
        /// <returns>The parser.</returns>
        public WqlParser<TIndexItem> CreateWqlParser<TIndexItem>()
            where TIndexItem : IIndexItem
        {
            Action<WqlParser<TIndexItem>> setup;

            lock (_syncWql)
            {
                if (!_wqlParserSetups.TryGetValue(typeof(TIndexItem), out var cached))
                {
                    cached = CreateWqlParserSetup<TIndexItem>();
                    _wqlParserSetups[typeof(TIndexItem)] = cached;
                }

                setup = (Action<WqlParser<TIndexItem>>)cached;
            }

            // every caller gets a parser of its own, since a caller may register more on it
            var parser = new WqlParser<TIndexItem>();
            setup(parser);

            return parser;
        }

        /// <summary>
        /// Builds the registrations a new parser of an item type receives. The caller holds the
        /// lock of the WQL registrations.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type of the parser.</typeparam>
        /// <returns>The registrations.</returns>
        private Action<WqlParser<TIndexItem>> CreateWqlParserSetup<TIndexItem>()
            where TIndexItem : IIndexItem
        {
            var register = typeof(WqlParser<TIndexItem>).GetMethod(nameof(WqlParser<TIndexItem>.RegisterFunction));
            var parameter = System.Linq.Expressions.Expression.Parameter(typeof(WqlParser<TIndexItem>));
            // a closed function serves its own item type only, an open one is closed with the
            // item type of the parser where its constraints admit it
            var functionTypes = _wqlFunctions
                .Select(x => x.IsGenericTypeDefinition ? CloseWqlFunction(x, typeof(TIndexItem)) : x)
                .Where(x => x is not null && typeof(IWqlExpressionNodeFilterFunction<TIndexItem>).IsAssignableFrom(x));
            Action<WqlParser<TIndexItem>>[] functions = [.. functionTypes.Select(x => System.Linq.Expressions.Expression.Lambda<Action<WqlParser<TIndexItem>>>
            (
                System.Linq.Expressions.Expression.Call(parameter, register.MakeGenericMethod(x)),
                parameter
            ).Compile())];
            IWqlPredicate<TIndexItem>[] predicates = [.. _wqlPredicates.Where(x => x.Key.Item == typeof(TIndexItem)).Select(x => (IWqlPredicate<TIndexItem>)x.Value)];
            Func<IEnumerable<IWqlAttribute<TIndexItem>>>[] sources = [.. _wqlAttributeSources
                .Where(x => x.Item == typeof(TIndexItem))
                .Select(x => (Func<IEnumerable<IWqlAttribute<TIndexItem>>>)x.Source)];

            var history = _wqlHistories.GetValueOrDefault(typeof(TIndexItem)) as IWqlHistoryProvider<TIndexItem>;

            var textPredicate = _wqlTextPredicates.GetValueOrDefault(typeof(TIndexItem));
            var ranking = _wqlRankings.GetValueOrDefault(typeof(TIndexItem)) as IWqlRanking<TIndexItem>;

            return parser =>
            {
                parser.HistoryProvider = history;
                parser.TextPredicate = textPredicate;
                parser.Ranking = ranking;

                foreach (var function in functions)
                {
                    function(parser);
                }

                foreach (var predicate in predicates)
                {
                    parser.RegisterPredicate(predicate);
                }

                foreach (var attribute in sources.SelectMany(x => x() ?? []))
                {
                    try
                    {
                        parser.RegisterAttribute(attribute);
                    }
                    catch (ArgumentException)
                    {
                        // a name no statement can write is no attribute of the statements
                    }
                }
            };
        }

        /// <summary>
        /// Unregisters a previously added WQL function type.
        /// </summary>
        /// <typeparam name="TFunction">The WQL function type implementing IWqlExpressionNodeFilterFunction.</typeparam>
        public void RemoveWqlFunction<TFunction>()
            where TFunction : IWqlExpressionNodeFilterFunction, new()
        {
            RemoveWqlFunction(typeof(TFunction));
        }

        /// <summary>
        /// Unregisters a previously added WQL function type, closed or open generic as it was
        /// registered.
        /// </summary>
        /// <param name="functionType">The function type.</param>
        public void RemoveWqlFunction(Type functionType)
        {
            lock (_syncWql)
            {
                _wqlFunctions.Remove(functionType);
                _wqlParserSetups.Clear();
            }
        }

        /// <summary>
        /// Closes the generic definition of a WQL function with an item type.
        /// </summary>
        /// <param name="definition">The generic definition of one type parameter.</param>
        /// <param name="itemType">The item type.</param>
        /// <returns>The closed type, or null if the definition does not admit the item type.</returns>
        private static Type CloseWqlFunction(Type definition, Type itemType)
        {
            if (definition.GetGenericArguments().Length != 1)
            {
                return null;
            }

            try
            {
                return definition.MakeGenericType(itemType);
            }
            catch (ArgumentException)
            {
                // the constraints of the definition exclude the item type
                return null;
            }
        }

        /// <summary>
        /// Returns the name of a closed WQL function, read from an instance.
        /// </summary>
        /// <param name="functionType">The closed function type, or null.</param>
        /// <returns>The name in lower case, or null without a type.</returns>
        private static string WqlFunctionName(Type functionType)
        {
            return functionType is null
                ? null
                : ((IWqlExpressionNodeFilterFunction)Activator.CreateInstance(functionType)).Name?.ToLowerInvariant();
        }

        /// <summary>
        /// The item type an open generic function is closed with to read its name.
        /// </summary>
        private sealed class WqlFunctionProbe : IIndexItem
        {
            /// <summary>
            /// Returns the id of the item.
            /// </summary>
            public Guid Id => Guid.Empty;
        }

        /// <summary>
        /// Adds the provided items to the index document (reindex operation).
        /// </summary>
        /// <typeparam name="TIndexItem">The item type implementing IIndexItem.</typeparam>
        /// <param name="items">The items to add.</param>
        public void ReIndex<TIndexItem>(IEnumerable<TIndexItem> items)
            where TIndexItem : IIndexItem
        {
            if (items is null)
            {
                return;
            }

            var document = GetIndexDocument<TIndexItem>();
            if (document is null)
            {
                return;
            }

            foreach (var item in items)
            {
                document.Add(item);
            }
        }

        /// <summary>
        /// Adds the provided items asynchronously to the index document with optional progress and cancellation.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type implementing IIndexItem.</typeparam>
        /// <param name="items">The items to add.</param>
        /// <param name="progress">Optional progress reporter (0..100).</param>
        /// <param name="token">Optional cancellation token.</param>
        public async Task ReIndexAsync<TIndexItem>(IEnumerable<TIndexItem> items, IProgress<int> progress = null, CancellationToken token = default)
            where TIndexItem : IIndexItem
        {
            if (items is null)
            {
                return;
            }

            var document = GetIndexDocument<TIndexItem>();
            if (document is null)
            {
                return;
            }

            var list = items as IList<TIndexItem> ?? [.. items];
            var count = list.Count;

            if (count == 0)
            {
                progress?.Report(100);
                return;
            }

            int i = 0;

            foreach (var item in list)
            {
                if (token.IsCancellationRequested)
                {
                    // do not throw on cancellation; exit gracefully to satisfy test expectations
                    return;
                }

                await document.AddAsync(item).ConfigureAwait(false);

                if (progress is not null)
                {
                    // compute percentage based on completed items
                    var percent = (int)Math.Round(((i + 1) / (double)count) * 100.0, MidpointRounding.AwayFromZero);
                    percent = Math.Max(0, Math.Min(100, percent));
                    progress.Report(percent);
                }

                i++;
            }
        }

        /// <summary>
        /// Creates and registers a new index document for the given type and culture.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type implementing IIndexItem.</typeparam>
        /// <param name="culture">The culture to use for tokenization.</param>
        /// <param name="type">The index storage type (default: memory).</param>
        public void Create<TIndexItem>(CultureInfo culture, IndexType type = IndexType.Memory)
            where TIndexItem : IIndexItem
        {
            culture ??= CultureInfo.InvariantCulture;

            lock (_syncDocs)
            {
                if (_documents.ContainsKey(typeof(TIndexItem)))
                {
                    return;
                }

                var context = new IndexDocumemntContext(Context, TokenAnalyzer);
                var document = new IndexDocument<TIndexItem>(context, type, culture);
                document.SchemaChanged += OnSchemaChanged;

                _documents.Add(typeof(TIndexItem), document);
            }
        }

        /// <summary>
        /// Closes and disposes the index document for TIndexItem.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type implementing IIndexItem.</typeparam>
        public void Close<TIndexItem>()
            where TIndexItem : IIndexItem
        {
            lock (_syncDocs)
            {
                if (_documents.Remove(typeof(TIndexItem), out IIndexDocument document))
                {
                    document.SchemaChanged -= OnSchemaChanged;
                    document.Dispose();
                }
            }
        }

        /// <summary>
        /// Asynchronously closes and disposes the index document for TIndexItem.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type implementing IIndexItem.</typeparam>
        public async Task CloseAsync<TIndexItem>()
            where TIndexItem : IIndexItem
        {
            IIndexDocument document = null;

            lock (_syncDocs)
            {
                if (_documents.Remove(typeof(TIndexItem), out document))
                {
                    document.SchemaChanged -= OnSchemaChanged;
                }
            }

            if (document is not null)
            {
                await Task.Run(() => document.Dispose())
                    .ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Drops (deletes) the on-disk structures for the document of TIndexItem and unregisters it.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type implementing IIndexItem.</typeparam>
        public void Drop<TIndexItem>()
            where TIndexItem : IIndexItem
        {
            IIndexDocument<TIndexItem> document = null;

            lock (_syncDocs)
            {
                if (_documents.Remove(typeof(TIndexItem), out IIndexDocument baseDoc))
                {
                    document = baseDoc as IIndexDocument<TIndexItem>;
                }
            }

            if (document is not null)
            {
                document.SchemaChanged -= OnSchemaChanged;

                // the document was unregistered but never released, so whatever the files did not
                // own - buffers, the stores' handles - stayed open with nobody left to close them
                try
                {
                    document.Drop();
                }
                finally
                {
                    document.Dispose();
                }
            }
        }

        /// <summary>
        /// Asynchronously drops the on-disk structures for the document of TIndexItem and unregisters it.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type implementing IIndexItem.</typeparam>
        public async Task DropAsync<TIndexItem>()
            where TIndexItem : IIndexItem
        {
            IIndexDocument<TIndexItem> document = null;

            lock (_syncDocs)
            {
                if (_documents.Remove(typeof(TIndexItem), out IIndexDocument baseDoc))
                {
                    document = baseDoc as IIndexDocument<TIndexItem>;
                    if (document is not null)
                    {
                        document.SchemaChanged -= OnSchemaChanged;
                    }
                }
            }

            if (document is not null)
            {
                try
                {
                    await document.DropAsync()
                        .ConfigureAwait(false);
                }
                finally
                {
                    document.Dispose();
                }
            }
        }

        /// <summary>
        /// Inserts a single item into its document.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type implementing IIndexItem.</typeparam>
        /// <param name="item">The item to insert.</param>
        public void Insert<TIndexItem>(TIndexItem item)
            where TIndexItem : IIndexItem
        {
            if (item is null)
            {
                return;
            }

            var document = GetIndexDocument<TIndexItem>();
            if (document is null)
            {
                return;
            }

            document.Add(item);
            OnChanged(new IndexChangedEventArgs(typeof(TIndexItem), IndexChangeKind.Insert, item));
        }

        /// <summary>
        /// Asynchronously inserts a single item into its document.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type implementing IIndexItem.</typeparam>
        /// <param name="item">The item to insert.</param>
        public async Task InsertAsync<TIndexItem>(TIndexItem item)
            where TIndexItem : IIndexItem
        {
            if (item is null)
            {
                return;
            }

            var document = GetIndexDocument<TIndexItem>();
            if (document is null)
            {
                return;
            }

            await document.AddAsync(item)
                .ConfigureAwait(false);
            OnChanged(new IndexChangedEventArgs(typeof(TIndexItem), IndexChangeKind.Insert, item));
        }

        /// <summary>
        /// Updates an item in its document.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type implementing IIndexItem.</typeparam>
        /// <param name="item">The item to update.</param>
        public void Update<TIndexItem>(TIndexItem item)
            where TIndexItem : IIndexItem
        {
            if (item is null)
            {
                return;
            }

            var document = GetIndexDocument<TIndexItem>();
            if (document is null)
            {
                return;
            }

            document.Update(item);
            OnChanged(new IndexChangedEventArgs(typeof(TIndexItem), IndexChangeKind.Update, item));
        }

        /// <summary>
        /// Asynchronously updates an item in its document.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type implementing IIndexItem.</typeparam>
        /// <param name="item">The item to update.</param>
        public async Task UpdateAsync<TIndexItem>(TIndexItem item)
            where TIndexItem : IIndexItem
        {
            if (item is null)
            {
                return;
            }

            var document = GetIndexDocument<TIndexItem>();
            if (document is null)
            {
                return;
            }

            await document.UpdateAsync(item)
                .ConfigureAwait(false);
            OnChanged(new IndexChangedEventArgs(typeof(TIndexItem), IndexChangeKind.Update, item));
        }

        /// <summary>
        /// Returns the number of items in the document.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type implementing IIndexItem.</typeparam>
        public uint Count<TIndexItem>()
            where TIndexItem : IIndexItem
        {
            var document = GetIndexDocument<TIndexItem>();
            if (document is null)
            {
                return 0;
            }

            return document.Count();
        }

        /// <summary>
        /// Asynchronously returns the number of items in the document.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type implementing IIndexItem.</typeparam>
        public async Task<uint> CountAsync<TIndexItem>()
            where TIndexItem : IIndexItem
        {
            var document = GetIndexDocument<TIndexItem>();
            if (document is null)
            {
                return 0;
            }

            return await document.CountAsync()
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Removes an item with the given id from its document.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type implementing IIndexItem.</typeparam>
        /// <param name="id">The unique id of the item to remove.</param>
        public void Delete<TIndexItem>(Guid id)
            where TIndexItem : IIndexItem
        {
            var item = All<TIndexItem>().FirstOrDefault(x => x.Id == id);
            Delete(item);
        }

        /// <summary>
        /// Removes the provided item from its document.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type implementing IIndexItem.</typeparam>
        /// <param name="item">The item to remove.</param>
        public void Delete<TIndexItem>(TIndexItem item)
            where TIndexItem : IIndexItem
        {
            var document = GetIndexDocument<TIndexItem>();
            if (document is null)
            {
                return;
            }

            document.Remove(item);

            if (item is not null)
            {
                OnChanged(new IndexChangedEventArgs(typeof(TIndexItem), IndexChangeKind.Delete, item));
            }
        }

        /// <summary>
        /// Asynchronously removes an item by id from its document.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type implementing IIndexItem.</typeparam>
        /// <param name="id">The unique id of the item to remove.</param>
        public async Task DeleteAsync<TIndexItem>(Guid id)
            where TIndexItem : IIndexItem
        {
            var item = All<TIndexItem>().FirstOrDefault(x => x.Id == id);
            await DeleteAsync(item)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously removes an item from its document.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type implementing IIndexItem.</typeparam>
        /// <param name="item">The item to remove.</param>
        public async Task DeleteAsync<TIndexItem>(TIndexItem item)
            where TIndexItem : IIndexItem
        {
            var document = GetIndexDocument<TIndexItem>();
            if (document is null)
            {
                return;
            }

            await document.RemoveAsync(item)
                .ConfigureAwait(false);

            if (item is not null)
            {
                OnChanged(new IndexChangedEventArgs(typeof(TIndexItem), IndexChangeKind.Delete, item));
            }
        }

        /// <summary>
        /// Clears all data from the document.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type implementing IIndexItem.</typeparam>
        public void Clear<TIndexItem>()
            where TIndexItem : IIndexItem
        {
            var document = GetIndexDocument<TIndexItem>();
            if (document is null)
            {
                return;
            }

            document.Clear();
            OnChanged(new IndexChangedEventArgs(typeof(TIndexItem), IndexChangeKind.Clear, null));
        }

        /// <summary>
        /// Asynchronously clears all data from the document.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type implementing IIndexItem.</typeparam>
        public async Task ClearAsync<TIndexItem>()
            where TIndexItem : IIndexItem
        {
            var document = GetIndexDocument<TIndexItem>();
            if (document is null)
            {
                return;
            }

            await document.ClearAsync()
                .ConfigureAwait(false);
            OnChanged(new IndexChangedEventArgs(typeof(TIndexItem), IndexChangeKind.Clear, null));
        }

        /// <summary> 
        /// Parses the specified WQL query string and returns a corresponding 
        /// enumerable. 
        /// </summary> 
        /// <typeparam name="TIndexItem"> 
        /// The item type implementing IIndexItem.
        /// </typeparam> 
        /// <param name="wql">
        /// The WQL query string to parse.
        /// </param>
        /// <returns> 
        /// The result contains an enumerable of TIndexItem produced from the WQL statement. 
        /// </returns>
        public IEnumerable<TIndexItem> Retrieve<TIndexItem>(string wql)
            where TIndexItem : IIndexItem
        {
            if (string.IsNullOrWhiteSpace(wql))
            {
                return Enumerable.Empty<TIndexItem>().AsQueryable();
            }

            var statement = CreateWqlParser<TIndexItem>().Parse(wql);

            return Retrieve(statement);
        }

        /// <summary>
        /// Parses the specified WQL statement and returns the corresponding
        /// enumerable.
        /// </summary>
        /// <typeparam name="TIndexItem">
        /// The item type implementing IIndexItem.
        /// </typeparam>
        /// <param name="wql">
        /// The WQL statement to evaluate.
        /// </param>
        /// <returns> 
        /// The result contains an enumerable of TIndexItem produced from the WQL statement. 
        /// </returns>
        public IEnumerable<TIndexItem> Retrieve<TIndexItem>(IWqlStatement<TIndexItem> wql)
            where TIndexItem : IIndexItem
        {
            if (wql is null || wql.HasErrors)
            {
                return Enumerable.Empty<TIndexItem>().AsQueryable();
            }

            var document = GetIndexDocument<TIndexItem>();
            if (document is null)
            {
                return Enumerable.Empty<TIndexItem>().AsQueryable();
            }

            return wql.Apply(document);
        }

        /// <summary> 
        /// Asynchronously returns an enumerable of TIndexItem based on the 
        /// specified WQL statement. 
        /// </summary> 
        /// <typeparam name="TIndexItem"> 
        /// The item type implementing IIndexItem. 
        /// </typeparam> 
        /// <param name="wql">The WQL statement to evaluate.</param> 
        /// <returns> 
        /// A task representing the asynchronous operation. The task result 
        /// contains an enumerable of TIndexItem produced from the WQL statement. 
        /// </returns>
        public async Task<IEnumerable<TIndexItem>> RetrieveAsync<TIndexItem>(string wql)
            where TIndexItem : IIndexItem
        {
            if (string.IsNullOrWhiteSpace(wql))
            {
                return Enumerable.Empty<TIndexItem>().AsQueryable();
            }

            var document = GetIndexDocument<TIndexItem>();
            if (document is null)
            {
                return Enumerable.Empty<TIndexItem>().AsQueryable();
            }

            return await Task.Run(() =>
            {
                var statement = CreateWqlParser<TIndexItem>().Parse(wql);

                return RetrieveAsync(statement);
            })
                .ConfigureAwait(false);
        }

        /// <summary> 
        /// Asynchronously returns an enumerable of TIndexItem based on the 
        /// specified WQL statement. 
        /// </summary> 
        /// <typeparam name="TIndexItem"> 
        /// The item type implementing IIndexItem. 
        /// </typeparam> 
        /// <param name="wql">The WQL statement to evaluate.</param> 
        /// <returns> 
        /// A task representing the asynchronous operation. The task result 
        /// contains an enumerable of TIndexItem produced from the WQL statement. 
        /// </returns>
        public async Task<IEnumerable<TIndexItem>> RetrieveAsync<TIndexItem>(IWqlStatement<TIndexItem> wql)
            where TIndexItem : IIndexItem
        {
            return await Task.Run(() =>
            {
                if (wql is null || wql.HasErrors)
                {
                    return Enumerable.Empty<TIndexItem>().AsQueryable();
                }

                var document = GetIndexDocument<TIndexItem>();
                if (document is null)
                {
                    return Enumerable.Empty<TIndexItem>().AsQueryable();
                }

                return wql.Apply(document);
            });
        }

        /// <summary>
        /// Returns all items from the document as an enumerable.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type implementing IIndexItem.</typeparam>
        /// <returns> 
        /// The task result contains an enumerable of all TIndexItem. 
        /// </returns>
        public IEnumerable<TIndexItem> All<TIndexItem>()
            where TIndexItem : IIndexItem
        {
            var document = GetIndexDocument<TIndexItem>();
            if (document is null)
            {
                return [];
            }

            return document.All;
        }

        /// <summary>
        /// Returns the registered document instance for the given item type, or null if not registered.
        /// </summary>
        /// <typeparam name="TIndexItem">The item type implementing IIndexItem.</typeparam>
        /// <returns> 
        /// The registered index document for the given item type, or null if no 
        /// document has been registered. 
        /// </returns>
        public IIndexDocument<TIndexItem> GetIndexDocument<TIndexItem>()
            where TIndexItem : IIndexItem
        {
            lock (_syncDocs)
            {
                if (_documents.TryGetValue(typeof(TIndexItem), out IIndexDocument res))
                {
                    return res as IIndexDocument<TIndexItem>;
                }
            }

            return null;
        }

        /// <summary>
        /// Handles the schema changed event and forwards it to subscribers.
        /// </summary>
        /// <param name="sender">The event source.</param>
        /// <param name="e">The event data.</param>
        protected virtual void OnSchemaChanged(object sender, IndexSchemaMigrationEventArgs e)
        {
            SchemaChanged?.Invoke(this, e);
        }

        /// <summary>
        /// Raises the changed event.
        /// </summary>
        /// <param name="e">The event data.</param>
        protected virtual void OnChanged(IndexChangedEventArgs e)
        {
            Changed?.Invoke(this, e);
        }

        /// <summary>
        /// Releases managed resources and disposes all registered documents and the token analyzer.
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            List<IIndexDocument> snapshot;

            lock (_syncDocs)
            {
                snapshot = [.. _documents.Values];
                _documents.Clear();
            }

            foreach (var document in snapshot)
            {
                try
                {
                    document.Dispose();
                }
                catch
                {
                    // swallow dispose exceptions to avoid teardown failures
                }
            }

            try
            {
                TokenAnalyzer?.Dispose();
            }
            catch
            {
                // swallow to avoid teardown failures
            }

            _disposed = true;
            GC.SuppressFinalize(this);
        }
    }
}