![WebExpress-Framework](https://raw.githubusercontent.com/webexpress-framework/.github/main/docs/assets/img/banner.png)

# WebExpress.WebIndex
The index model provides a reverse index to enable fast and efficient searching. A reverse 
index can significantly speed up access to the data. However, creating and storing a reverse 
index requires additional storage space and processing time. The storage requirement increases, 
especially with large amounts of data, which can be important. Therefore, it is important to 
weigh the pros and cons to achieve the best possible performance. The reverse index offers the 
added value of a fast and resource-saving full-text search and accepts the costs mentioned. The 
full-text search in `WebExpress` supports the following search options:

- Word search
- Wildcard search
- Phrase search (exact word sequence)
- Proximity search
- Fuzzy search

The indexing process begins with the analysis of documents, where the documents are broken 
down into smaller units, usually words or phrases. These broken-down units are then converted 
into normalized tokens. Normalization can take various forms, such as converting all letters 
to lowercase, removing punctuation, or reducing words to their stem. In addition, stop words 
are removed. Stop words are frequently occurring words like "and", "is", "in", which typically 
do not provide added value for the search. These words are filtered out to improve efficiency 
and reduce storage requirements. In many languages, words can appear in different forms that 
all refer to the same concept. Therefore, techniques such as stemming, or lemmatization are 
often applied to reduce different forms of a word to a common representation. These additional 
steps help improve the accuracy and relevance of search results and help keep the index compact 
and manageable. The normalized tokens are stored in a reverse index. This index is structured 
so that it lists the documents in which each token appears for each token. In addition to the 
tokens, more information is stored, such as the frequency of the tokens or the position of 
the tokens in the document. During the search process, the search words are tokenized and 
normalized in the same way, and then each token is looked up in the reverse index. The documents 
or positions found in the lists of all tokens are the search results. This method allows for a 
fast and efficient search, as the time-consuming part is carried out in advance during the 
indexing process and the actual search consists only of quick lookup operations in the reverse 
index.

```
┌──────────┐       indexing
│ document ├──────────────┐
└──────────┘              │
                          ▼
┌───────┐ searching ┌───────────┐       ┌─────────────────────────────────────────────────┐       ╔══════════╗
│ query ├──────────>│ tokenizer ├──────>│ stemming, lemmatization & stoppword filter pipe ├──────>║ WebIndex ║
└───────┘           └───────────┘       └─────────────────────────────────────────────────┘       ╚══════════╝
    ▲                                           results                                                 │
    └───────────────────────────────────────────────────────────────────────────────────────────────────┘
```

Stemming and lemmatization are text preprocessing techniques in natural language processing (NLP). They 
reduce the inflected forms of words in a text dataset to a common root form or dictionary form, also 
known as a "lemma" in computational linguistics.

Stemming usually refers to a crude heuristic process that trims the ends of words in the hope 
of achieving this goal mostly correctly, and often involves removing derivational affixes. Stemming 
algorithms attempt to find the common roots of different inflections by cutting off the endings or 
beginnings of the word.

Lemmatization usually refers to doing things correctly, using a vocabulary and morphological analysis 
of words, usually with the aim of removing only inflectional endings and returning the base or dictionary 
form of a word, known as a lemma. Unlike stemming, which operates on a single word without knowledge of 
the context, lemmatization can distinguish between words that have different meanings depending on the 
part of speech.

These techniques are particularly useful in information search systems such as search engines, where 
users can submit a query using one word (e.g., "meditate") but expect results that use any inflected 
form of the word (e.g. "meditated", "meditation", etc).

In this instance, indexing is performed on two documents by executing a series of operations: tokenization, 
normalization, and stop-word removal. The outcome of these operations is a multi-dimensional table, which 
serves as a representation of the reverse index.

```
┌document a────────────────────────────────────────┐      ┌document b────────────────────────────────────────┐
│ No, fine, no , good, fine, good. You know Marty, │      │ Thanks a lot, kid. Now, of course not, Biff, now,│
│ you look so familiar, do I know your mother? Hey │      │ I wouldn't want that to happen. I'm gonna ram    │
│ man, the dance is over. Unless you know someone  │      │ him. Well, Marty, I want to thank you for all    │
│ else who could play the guitar. Who's are these? │      │ your good advice, I'll never forget it. Doc,     │
│ Maybe you were adopted.                          │      │ look, all we need is a little plutonium.         │
└──────────────────────┬───────────────────────────┘      └──────────────────────┬───────────────────────────┘
                       │                                                         │
                       │                                                         │
                       ▼                                                         ▼
┌normalized document a─────────────────────────────┐      ┌normalized document b─────────────────────────────┐
│ no fine no good fine good you know marty         │      │ thank a lot kid now of course not biff now       │
│ you look so familiar do i know your mother hey   │      │ i would not want that to happen i am gonna ram   │
│ man the dance is over unless you know someone    │      │ him well marty i want to thank you for all       │
│ else who could play the guitar who is are these  │      │ your good advice i will never forget it doc      │
│ maybe you were adopted                           │      │ look all we need is a little plutonium           │
└──────────────────────┬───────────────────────────┘      └──────────────────────┬───────────────────────────┘
                       │                                                         │
                       │                                                         │
                       ▼                                                         ▼
┌stopword cleaned document a───────────────────────┐      ┌stopword cleaned document b───────────────────────┐
│ fine good fine good know marty                   │      │ thank lot kid course biff                        │
│ look familiar know mother                        │      │ would want happen gonna ram                      │
│ dance unless know someone                        │      │ well marty want thank                            │
│ else could play guitar these                     │      │ good advice never forget doc                     │
│ maybe adopted                                    │      │ look need little plutonium                       │
└─────────────────────┬────────────────────────────┘      └─────────────────────┬────────────────────────────┘
                      │                                                         │
                      │                                                         │
                      └───────────────┐                       ┌─────────────────┘
                                      ▼                       ▼
                          ╔WebIndex═══════════════════════════════════════╗
                          ║ Term      │ Fequency │ Documnet │ Position    ║
                          ║═══════════════════════════════════════════════║
                          ║ adopted   │ 1        │ a        │ 211         ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ advice    │ 1        │ b        │ 153         ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ biff      │ 1        │ b        │ 40          ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ could     │ 1        │ a        │ 156         ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ course    │ 1        │ b        │ 28          ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ dance     │ 1        │ a        │ 108         ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ doc       │ 1        │ b        │ 183         ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ else      │ 1        │ a        │ 147         ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ familiar  │ 1        │ a        │ 62          ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ fine      │ 2        │ a        │ 5           ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ forget    │ 1        │ b        │ 22          ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ gonna     │ 1        │ b        │ 87          ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ good      │ 3        │ a        │ 16, 28      ║
                          ║           │          │ b        │ 148         ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ guitar    │ 1        │ a        │ 171         ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ happen    │ 1        │ b        │ 75          ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ kid       │ 1        │ b        │ 15          ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ know      │ 3        │ a        │ 38, 77, 134 ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ little    │ 1        │ b        │ 211         ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ look      │ 2        │ a        │ 54          ║
                          ║           │          │ b        │ 188         ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ lot       │ 1        │ b        │ 10          ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ marty     │ 2        │ a        │ 43          ║
                          ║           │          │ b        │ 108         ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ maybe     │ 1        │ a        │ 196         ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ mother    │ 1        │ a        │ 87          ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ need      │ 1        │ b        │ 201         ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ never     │ 1        │ b        │ 166         ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ play      │ 1        │ a        │ 162         ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ plutonium │ 1        │ b        │ 218         ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ ram       │ 1        │ b        │ 93          ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ someone   │ 1        │ a        │ 139         ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ thank     │ 2        │ b        │ 0, 125      ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ these     │ 1        │ a        │ 189         ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ unless    │ 1        │ a        │ 123         ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ want      │ 2        │ b        │ 62, 117     ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ well      │ 1        │ b        │ 102         ║
                          ║───────────┼──────────┼──────────┼─────────────║
                          ║ would     │ 1        │ b        │ 53          ║
                          ╚═══════════════════════════════════════════════╝
                                                 ▲
                                                 │
                                                 │
                                    ┌stop word cleaned query──┐
                                    │ marty play guitar       │
                                    └─────────────────────────┘
                                                 ▲
                                                 │
                                                 │
                                    ┌normalized query─────────┐
                                    │ marty play the guitar   │
                                    └─────────────────────────┘
                                                 ▲
                                                 │
                                                 │
                                    ┌query───────┴─────────────┐
                                    │ 'Marty play the guitar.' │
                                    └──────────────────────────┘
```

`WebIndex` is an efficient system that combines document store and reverse indices to support 
a variety of search options. The `IndexDocumentStore` stores all instances of a document for 
quick access, regardless of other persistent storage forms such as databases. On the other hand, 
the reverse index is created for each field `IndexField` of a document unless it is marked with 
`IndexIgnore`. The field contents are tokenized, normalized, and filtered to create the terms of 
the reverse index. Each term in the reverse index is associated with a posting that contains the 
IDs of the document instances that contain the term. The position where the term was found within 
the attribute value is stored in the position. There can be multiple positions for each posting. 
When searching for one or more terms, the IDs of the instances and their positions within the 
attribute values can be determined.

```
╔IndexManager══════════════════════════════════════════╗
║   ┌──────────┐                                       ║
║   │ WebIndex │                                       ║
║   └────┬─────┘                                       ║
║      1 │                                             ║
║        │            ┌IndexDocumentStore---------┐    ║
║      * ▼            ¦                           ¦    ║
║ ┌───────────────┐ 1 ¦ * ┌──────┐                ¦    ║
║ │ IndexDocument ├──────►│ Item │                ¦    ║
║ └──────┬────────┘   ¦   └──────┘                ¦    ║
║      1 │            └---------------------------┘    ║
║        │                                             ║
║      * ▼                                             ║
║  ┌────────────┐                                      ║
║  │ IndexField │                                      ║
║  └─────┬──────┘                                      ║
║      1 │                                             ║
║ ┌------│--------IndexReverse┐                        ║
║ ¦    * ▼                    ¦                        ║
║ ¦  ┌──────┐                 ¦                        ║
║ ¦  │ Term │                 ¦                        ║
║ ¦  └───┬──┘                 ¦                        ║
║ ¦    1 │                    ¦                        ║
║ ¦      │                    ¦                        ║
║ ¦    * ▼                    ¦                        ║
║ ¦ ┌─────────┐               ¦                        ║
║ ¦ │ Posting │               ¦                        ║
║ ¦ └────┬────┘               ¦                        ║
║ ¦    1 │                    ¦                        ║
║ ¦      │                    ¦                        ║
║ ¦    * ▼                    ¦                        ║
║ ¦ ┌──────────┐              ¦                        ║
║ ¦ │ Position │              ¦                        ║
║ ¦ └──────────┘              ¦                        ║
║ └---------------------------┘                        ║
╚══════════════════════════════════════════════════════╝
```

# IndexManager
The index manager is a central component of the `WebIndex` system and serves as the primary interface 
for interacting with the indexing functions. It is responsible for managing the various `IndexDocuments` 
that are created in `WebIndex`. Each `IndexDocument` represents a collection of documents that need to 
be indexed, and the index manager ensures that these documents are indexed correctly and efficiently. In 
addition, the index manager provides functions for adding, updating, and deleting documents in the 
index. It also enables the execution of search queries on the index and returns the corresponding 
results. Finally, the index manager provides high control over the indexing process by allowing certain 
fields to be excluded from indexing or determining whether the index should be created in main memory or 
persistently in the file system. An `IndexDocument` created in main memory enables faster indexing and 
searching. However, the number of objects it can support is limited and depends on the size of the 
available main memory. Therefore, it is important to weigh the pros and cons and choose the best solution 
for the specific requirements. The following diagram serves as a guide to estimate the performance and 
resources required when using the file-based approach: 

```
                                                             TIME CHART                                        >01:50
  [h] ▲ [ms]                                                                                                        ▓
      │                                                                                                             ▓ 
 0:24 ┼ 12                                                                                                          ≈ 
 0:23 ┤                                                                                                             ▓ 
 0:22 ┼ 11                                                                                                          ▓ 
 0:21 ┤                                                                                                             ▓ 
 0:20 ┼ 10                                                                                                          ▓ 
 0:19 ┤                                                                                                             ▓ 
 0:18 ┼ 9                                                                                                           ▓ 
 0:17 ┤                                                                                                             ▓ 
 0:16 ┼ 8                                                                                                           ▓ 
 0:15 ┤                                                                                                             ▓ 
 0:14 ┼ 7                                                                                                           ▓ 
 0:13 ┤                                                                                                             ▓ 
 0:12 ┼ 6                                                                                              0:11         ▓ 
 0:11 ┤                                                                                      0:10         ▓         ▓>5
 0:10 ┼ 5                                                                                       ▓         ▓         ▓░
 0:09 ┤                                                                            0:08         ▓         ▓         ▓░
 0:08 ┼ 4                                                                0:07         ▓         ▓         ▓         ▓░
 0:06 ┤                                                        0:06         ▓         ▓         ▓         ▓         ▓░
 0:06 ┼ 3                                            0:05         ▓         ▓         ▓         ▓         ▓         ▓░
 0:05 ┤                                    0:04         ▓         ▓         ▓         ▓4        ▓         ▓         ▓░
 0:04 ┼ 2                        0:03         ▓         ▓         ▓         ▓         ▓░        ▓3        ▓         ▓░
 0:03 ┤          2     0:02         ▓         ▓         ▓2        ▓2        ▓2        ▓░        ▓░        ▓2        ▓░
 0:02 ┼ 1    0:01░        ▓1        ▓1        ▓1        ▓░        ▓░        ▓░        ▓░        ▓░        ▓░        ▓░
 0:01 ┤         ▓░        ▓░        ▓░        ▓░        ▓░        ▓░        ▓░        ▓░        ▓░        ▓░        ▓░
      └──────────┬─────────┬─────────┬─────────┬─────────┬─────────┬─────────┬─────────┬─────────┬─────────┬───~~~───┬─────►
              10,000    20,000    30,000    40,000    50,000    60,000    70,000    80,000    90,000    100,000  1,000,000 [items]
              
        ▓ - time required to reindex in [h]
        ░ - time required to retrieve in [ms]
```

```
                                                         STORAGE SPACE CHART                                    >5,000
 [MB] ▲                                                                                                              ▒
      │                                                                                                    573       ≈
  550 ┤                                                                                                    ▒         ▒
      │                                                                                          516       ▒         ▒
  500 ┤                                                                                          ▒         ▒    1,525▒
      │                                                                                460       ▒         ▒        █▒
  450 ┤                                                                                ▒         ▒         ▒        ≈▒
      │                                                                                ▒         ▒         ▒        █▒
  400 ┤                                                                      403       ▒         ▒         ▒        █▒
      │                                                                      ▒         ▒         ▒         ▒        █▒
  350 ┤                                                            345       ▒         ▒         ▒         ▒        █▒
      │                                                            ▒         ▒         ▒         ▒         ▒        █▒
  300 ┤                                                  291       ▒         ▒         ▒         ▒         ▒        █▒
      │                                                  ▒         ▒         ▒         ▒         ▒         ▒        █▒
  250 ┤                                                  ▒         ▒         ▒         ▒         ▒         ▒        █▒
      │                                        234       ▒         ▒         ▒         ▒         ▒         ▒        █▒
  200 ┤                                        ▒         ▒         ▒         ▒         ▒         ▒         ▒        █▒
      │                              178       ▒         ▒         ▒         ▒         ▒         ▒         ▒        █▒
  150 ┤                              ▒         ▒         ▒         ▒         ▒         ▒         ▒      152▒        █▒
      │                    121       ▒         ▒         ▒         ▒         ▒      122▒      137▒        █▒        █▒
  100 ┤                    ▒         ▒         ▒         ▒         ▒      107▒        █▒        █▒        █▒        █▒
      │          65        ▒         ▒       61▒       76▒       91▒        █▒        █▒        █▒        █▒        █▒
   50 ┤        15▒       30▒       45▒        █▒        █▒        █▒        █▒        █▒        █▒        █▒        █▒
      │         █▒        █▒        █▒        █▒        █▒        █▒        █▒        █▒        █▒        █▒        █▒
      └──────────┬─────────┬─────────┬─────────┬─────────┬─────────┬─────────┬─────────┬─────────┬─────────┬───~~~───┬─────►
              10,000    20,000    30,000    40,000    50,000    60,000    70,000    80,000    90,000    100,000  1,000,000 [items]
          
        █ - payload in [MB], calculation: payload = item count * (100 wrods * 15 character + 99 spaces) / 1024 / 1024
        ▒ - storage space required in [MB]
```

It should be noted that the actual execution times and memory consumption depend heavily on the platform 
on which WebExpress-WebIndex is operated. In addition, the vocabulary, the content of the documents and 
the number of IndexFields have a significant impact on the performance of the system. The measured values 
apply to the following conditions: The document contains a field with 100 words each consisting of 15 
characters. The words come from a vocabulary of 20,000 words. The series of measurements was created on 
the following system: 

- OS: Windows 11 64bit 
- System: Intel NUC-13 
- Processor: Intel i7-1360P 
- RAM: 64,0 GB (SODIMM 3200 MHz) RAM
- HDD: Samsung SSD 990 Pro 2TB

The `IndexManager` class offers a variety of functions for managing and optimizing indexed data. Here are some of the main 
methods and properties of this class:

- `IIndexContext Context`: The context of the index.
- `void Initialization(IIndexContext context)`: Initialization of the IndexManager.
- `void RegisterPipeState(IIndexPipeStage pipeStage)`: Registers a pipe state for processing the tokens.
- `void RegisterWqlFunction<TFunction>()`: Registers a wql function.
- `void ReIndex<TIndexItem>(IEnumerable<TIndexItem> items)`: Reindexing of the index.
- `Task ReIndexAsync<TIndexItem>(IEnumerable<TIndexItem> items, IProgress<int> progress, CancellationToken token)`: Performs an asynchronous reindexing of a collection of index items.
- `void Create<TIndexItem>(CultureInfo culture, IndexType type)`: Registers a data type in the index.
- `void Close<TIndexItem>()`: Closes the index file of type T.
- `Task CloseAsync<TIndexItem>()`: Asynchronously closes the index file of type T.
- `void Drop<TIndexItem>()`: Drops all index documents of type T.
- `Task DropAsync<TIndexItem>()`: Asynchronously drops all index documents of type T.
- `void Insert<TIndexItem>(TIndexItem item)`: Adds an item to the index.
- `Task InsertAsync<TIndexItem>(TIndexItem item)`: Performs an asynchronous addition of an item in the index.
- `void Update<TIndexItem>(TIndexItem item)`: Updates an item in the index.
- `Task UpdateAsync<TIndexItem>(TIndexItem item)`: Performs an asynchronous update of an item in the index.
- `void Delete<T>(TIndexItem item)`: Removes an item from the index.
- `uint Count<TIndexItem>()`: Counts the number of items of the index.
- `Task<int> CountAsync<TIndexItem>()`:  Performs an asynchronous determination of the number of elements.
- `Task DeleteAsync<TIndexItem>(TIndexItem item)`: Removes an item from the index asynchronously.
- `void Clear<TIndexItem>()`: Removed all data from the index.
- `Task ClearAsync<TIndexItem>()`: Removed all data from the index asynchronously.
- `IEnumerable<TIndexItem> Retrieve<TIndexItem>(string wql)`: Executes a WQL statement.
- `IEnumerable<TIndexItem> Retrieve<TIndexItem>(IWqlStatement<TIndexItem> wql)`: Executes a WQL statement.
- `Task<IEnumerable<TIndexItem>> RetrieveAsync<TIndexItem>(string wql)`: Executes a wql statement asynchronously.
- `Task<IEnumerable<TIndexItem>> RetrieveAsync<TIndexItem>(IWqlStatement<TIndexItem> wql)`: Executes a wql statement asynchronously.
- `IEnumerable<TIndexItem> All<TIndexItem>()`: Returns all documents from the index.
- `IIndexDocument<TIndexItem> GetIndexDocument<TIndexItem>()`: Returns an index type based on its type.
- `void Dispose()`: Disposes of the resources used by the current instance.

## IndexDocument
An `IndexDocument` representing a class that implements the `IIndexItem` interface. Each `IndexDocument` 
contains a collection of fields that hold the data to be indexed. These fields can contain various types 
of data, such as text, numbers, or dates. During the indexing process, the data in these fields are 
analyzed and tokenized, then stored in the reverse index. In addition to the reverse index, an `IndexDocument` 
also includes a document store for quick access to the existing instances. When a search query is made for 
one or more terms, the IDs of the instances that match the terms are identified in the reverse index and 
supplemented with the corresponding instances in the document store and returned to the searcher.

## IndexField
An `IndexField` is a property (C# property) in an index document that can accommodate various types 
of values, such as text, numbers, or other data. Each field is stored in a reverse index, which converts 
the field values into terms and associates them with document IDs and positional data in the reverse 
index. The name and type of the field are essential pieces of information used during indexing and searching. 
If a field is marked with the IndexIgnore attribute, it will be excluded from the indexing process.

```
                                                                                       ┌───────────────┐
                              ┌───────────────┐       ┌────────────────────┐           │ <<interface>> │
                              │ IndexDocument ├───────┤ IndexDocumentStore │           │ IIndexItem    │
                              └──────┬────────┘       └────────────────────┘           └───────────────┘
                                     │                                                         ▲
        ┌──────────────────┬─────────┴────────┬──────────────────┐                             ¦
        │ Property 1       │ Property 2       │ Property …       │ Property n           ┌─────────────┐
 ┌──────┴───────┐   ┌──────┴───────┐   ┌──────┴───────┐   ┌──────┴───────┐              │ MyIndexItem │
 │ IndexField 1 │   │ IndexField 2 │   │ IndexField … │   │ IndexField n │       <-->   ├─────────────┤
 └──────┬───────┘   └──────┬───────┘   └──────┬───────┘   └──────┬───────┘              │ Property 1  │
        │                  │                  │                  │                      │ Property 2  │
┌───────┴────────┐ ┌───────┴────────┐ ┌───────┴────────┐ ┌───────┴────────┐             │ Property …  │
│ IndexReverse 1 │ │ IndexReverse 2 │ │ IndexReverse … │ │ IndexReverse n │             │ Property n  │
└────────────────┘ └────────────────┘ └────────────────┘ └────────────────┘             ├─────────────┤
                                                                                        └─────────────┘
```
## IndexSchema
The index schema file contains important metadata, which provides detailed information about the 
structure and characteristics of the provide indexes. In addition, the file contains a precise object 
description of the document captured by the index and is managed. Furthermore, the JSON (JavaScript 
Object Notation) format is used for the index schema file and the have the extension `*.ws`.

## IndexStore
In a filesystem where the `WebIndex` is stored, a process is carried out where an inverted index 
is created for each field. These indexes are stored as files named `<document name>.<field name>.wrt` for text 
fields and `<document name>.<field name>.wrn` for numeric fields. In parallel, a special storage area known as the document store `<document name>.wds` is set 
up for each document. In this storage area, the document’s data is redundantly stored to enable quick 
access. The structure of these files follows a uniform format that is divided into various segments. Each 
of these segments is identifiable by a unique address and has a specific length. There is the option to 
specify whether a particular segment should be stored in the cache. If a segment is no longer needed, it 
can be removed from the main memory. These features contribute to efficient use of storage and improve 
the system performance.

```
         ╔Header═════════════╗
  3 Byte ║ "wds"|"wrt"|"wrn" ║ identification (magic number) of the file `wds` for IndexDocumentStore and `wrt` or 'wrn' for IndexReverse
  1 Byte ║ Version           ║ the file version
         ╠Allocator══════════╣ 
  8 Byte ║ NextFreeAddr      ║ the next free address
  8 Byte ║ FreeListAddr      ║ the address to the free list
         ╠Statistic══════════╣
  4 Byte ║ Count             ║ the number of elements in the file
         ╠Body═══════════════╣
         ║                   ║ a variable memory area in which the data is stored
         ╚~~~~~~~~~~~~~~~~~~~╝
```

The version in the header names the layout of the segments that follow. It is raised whenever the size or the
structure of a segment on disk changes, because a file of another layout cannot be read with the current one:
every address after the first changed segment would point into the middle of another record.

| File  | Version | Layout
|-------|---------|------------------------------------------------------------------------------------
| `wds` | 1       | document store
| `wrt` | 1       | term index
| `wrn` | 1       | numeric index; a key holds a whole number exactly and a fraction as its shortest round-trip value (0.1, not the binary 0.1000000000000000055511151231), the rule the WQL conversion follows

A reverse index holds derived data only - every value it contains is in the document store as well. When a
reverse index file of another version is opened, it is therefore not converted but discarded, created anew
and filled again from the document store, so an index written by an earlier release keeps working after an
update without a manual reindex. A reverse index file that is missing while the document store holds items is
filled the same way. The rebuilt file carries the current version from its first byte on, so the version cannot
tell a complete rebuild from an interrupted one; a marker file `*.rebuild` next to it exists for as long as the
rebuild runs, and a marker found on the next start discards the partial file and rebuilds it again. All reverse
indexes of a type that need a rebuild are filled from a single pass over the document store. A file shorter
than its header is discarded and rebuilt as well: it was cut off before its header reached the disk, holds
nothing and could not be opened. Any other file that carries another identifier is not touched; opening it 
fails, as it is no index of the expected kind, and the file is released again rather than staying locked. The 
schema file `*.ws` is JSON and carries no version.

Unused memory areas in the file are represented by the `Free` segment, which is located in the body area 
variable and forms a linked list. The `Allocator` points to the first element of this list.

```
         ╔Free═══════════════╗
  8 Byte ║ SuccessorAddr     ║ pointer to the address of the next element of a sorted list or 0 if there is no element
         ╚═══════════════════╝
```

When new documents are indexed, the new segments are accommodated in a free storage area in the file. Initially, 
this is the end of the file. In fragmented files, where segments have already been deleted, the freed storage 
areas are reused. The `Allocator` in the header always points to the next free storage space with `NextFreeAddr`.

### Example alloc
In this example, segments 2 and 3 are successively added. It is important to note that segment 1 already exists.

```
         initial                    add segment 2               add segment 3

 0 ╔Header═════════════╗        ╔Header═════════════╗        ╔Header═════════════╗
   ║ "wds"|"wrt"|"wrn" ║        ║ "wds"|"wrt"|"wrn" ║        ║ "wds"|"wrt"|"wrn" ║
 3 ╠Allocator══════════╣        ╠Allocator══════════╣        ╠Allocator══════════╣
   ║ 2                 ║        ║ 3                 ║        ║ 4                 ║
   ║ 0                 ║        ║ 0                 ║        ║ 0                 ║
19 ╠Statistic══════════╣        ╠Statistic══════════╣        ╠Statistic══════════╣
   ║ 1                 ║        ║ 2                 ║        ║ 3                 ║
23 ╠Body═══════════════╣        ╠Body═══════════════╣        ╠Body═══════════════╣
   ║     ┌Seg:  1┐     ║    =>  ║     ┌Seg:  1┐     ║    =>  ║     ┌Seg:  1┐     ║
   ║     │       │     ║        ║     │       │     ║        ║     │       │     ║
   ║     └───────┘     ║        ║     └───────┘     ║        ║     └───────┘     ║
   ╚═══════════════════╝        ║     ┌Seg:  2┐     ║        ║     ┌Seg:  2┐     ║
                                ║     │   +   │     ║        ║     │       │     ║
                                ║     └───────┘     ║        ║     └───────┘     ║
                                ╚═══════════════════╝        ║     ┌Seg:  3┐     ║
                                                             ║     │   +   │     ║
                                                             ║     └───────┘     ║
                                                             ╚═══════════════════╝
```

Free spaces are stored in a linked list that represents the free segments in the file. These can be reused 
to store new data. Unused Segments are replaced by the `free` segment.

### Example Free
In this example, segments 2, 1 and 4 are sequentially released and consolidated.

```
         initial                  remove segment 2             remove segment 1             remove segment 4

 0 ╔Header═════════════╗        ╔Header═════════════╗        ╔Header═════════════╗        ╔Header═════════════╗
   ║ "wds"|"wrt"|"wrn" ║        ║ "wds"|"wrt"|"wrn" ║        ║ "wds"|"wrt"|"wrn" ║        ║ "wds"|"wrt"|"wrn" ║
 3 ╠Allocator══════════╣        ╠Allocator══════════╣        ╠Allocator══════════╣        ╠Allocator══════════╣
   ║ 5                 ║        ║ 5                 ║        ║ 5                 ║        ║ 5                 ║
   ║ 0                 ║        ║ 2                 ║─┐      ║ 1                 ║─┐      ║ 4                 ║───┐
19 ╠Statistic══════════╣        ╠Statistic══════════╣ │      ╠Statistic══════════╣ │      ╠Statistic══════════╣   │
   ║ 4                 ║        ║ 3                 ║ │      ║ 2                 ║ │      ║ 1                 ║   │
23 ╠Body═══════════════╣        ╠Body═══════════════╣ │      ╠Body═══════════════╣ │      ╠Body═══════════════╣   │
   ║     ┌Seg:  1┐     ║    =>  ║     ┌Seg:  1┐     ║ │  =>  ║     ┌Free: 1┐     ║◄┘  =>  ║     ┌Free: 1┐     ║◄─┐│
   ║     │       │     ║        ║     │       │     ║ │      ║     │   X   │     ║─┐      ║     │       │     ║─┐││
   ║     └───────┘     ║        ║     └───────┘     ║ │      ║     └───────┘     ║ │      ║     └───────┘     ║ │││
   ║     ┌Seg:  2┐     ║        ║     ┌Free: 2┐     ║◄┘      ║     ┌Free: 2┐     ║◄┘      ║     ┌Free: 2┐     ║◄┘││
   ║     │       │     ║        ║     │   X   │     ║        ║     │       │     ║        ║     │       │     ║  ││
   ║     └───────┘     ║        ║     └───────┘     ║        ║     └───────┘     ║        ║     └───────┘     ║  ││
   ║     ┌Seg:  3┐     ║        ║     ┌Seg:  3┐     ║        ║     ┌Seg:  3┐     ║        ║     ┌Seg:  3┐     ║  ││
   ║     │       │     ║        ║     │       │     ║        ║     │       │     ║        ║     │       │     ║  ││
   ║     └───────┘     ║        ║     └───────┘     ║        ║     └───────┘     ║        ║     └───────┘     ║  ││
   ║     ┌Seg:  4┐     ║        ║     ┌Seg:  4┐     ║        ║     ┌Seg:  4┐     ║        ║     ┌Free: 4┐     ║◄─┼┘
   ║     │       │     ║        ║     │       │     ║        ║     │       │     ║        ║     │   X   │     ║──┘
   ║     └───────┘     ║        ║     └───────┘     ║        ║     └───────┘     ║        ║     └───────┘     ║
   ╚═══════════════════╝        ╚═══════════════════╝        ╚═══════════════════╝        ╚═══════════════════╝
```

The repurposing of unused segments reduces the space requirements of files, particularly for highly fluctuating 
index files. This practice not only optimizes storage but also enhances the overall performance and efficiency 
of data management systems. It is especially beneficial in environments where data is frequently updated or 
deleted, leading to a high turnover of index files. By reusing these segments, the system can maintain optimal 
performance while minimizing the need for additional storage space.

### Example realloc
This example reallocates a segment using the available free space. Since the size of the segments is fixed, 
it is irrelevant which free one Segment is reused. For efficiency reasons, the first element from the list 
of free segments is always used.

```
         initial                  realloc segment 4

 0 ╔Header═════════════╗        ╔Header═════════════╗
   ║ "wds"|"wrt"|"wrn" ║        ║ "wds"|"wrt"|"wrn" ║
 3 ╠Allocator══════════╣        ╠Allocator══════════╣
   ║ 5                 ║        ║ 5                 ║
   ║ 4                 ║───┐    ║ 1                 ║─┐
19 ╠Statistic══════════╣   │    ╠Statistic══════════╣ │
   ║ 1                 ║   │    ║ 2                 ║ │
23 ╠Body═══════════════╣   │    ╠Body═══════════════╣ │
   ║     ┌Free: 1┐     ║◄─┐│=>  ║     ┌Seg: 1─┐     ║◄┘
   ║     │       │     ║─┐││    ║     │       │     ║─┐
   ║     └───────┘     ║ │││    ║     └───────┘     ║ │
   ║     ┌Free: 2┐     ║◄┘││    ║     ┌Free: 2┐     ║◄┘
   ║     │       │     ║  ││    ║     │       │     ║
   ║     └───────┘     ║  ││    ║     └───────┘     ║
   ║     ┌Seg:  3┐     ║  ││    ║     ┌Seg:  3┐     ║
   ║     │       │     ║  ││    ║     │       │     ║
   ║     └───────┘     ║  ││    ║     └───────┘     ║
   ║     ┌Free: 4┐     ║◄─┼┘    ║     ┌Seg:  4┐     ║
   ║     │       │     ║──┘     ║     │   x   │     ║
   ║     └───────┘     ║        ║     └───────┘     ║
   ╚═══════════════════╝        ╚═══════════════════╝
```

### Caching
Caching is an efficient technique for optimizing data access by enabling fast access to frequently used 
data and simultaneously reducing the load on the file system. It stores frequently used data in memory, 
which speeds up access to this data as it does not have to be retrieved from the hard drive again. For 
write accesses, the data is first written to the read cache. The read cache uses a hash map to allow 
random access to the cached segments. Each cached segment has a defined lifetime. If this has expired, 
the segments are removed from the read cache, unless they have been marked as immortal via the `SegmentCached` 
attribute. The maximum size of the read cache can be determined using the `IndexStorageReadBuffer.MaxCachedSegments` 
parameter. The size influences all `IndexStore` files and can be changed during operation. However, it should 
be noted that if the size of memory already allocated will not be released.


## IndexDocumentStore
A `IndexDocumentStore` is a data structure in which each key is associated with a value. This allows 
efficient retrieval and retrieval of data based on the key. The document store plays a crucial role in 
improving the efficiency of queries by enabling direct access to the document instances that contain the 
desired terms. The internal structure of the document store:

```
         ╔Header═════════════╗
  3 Byte ║ "wds"             ║ identification (magic number) of the file
  1 Byte ║ Version           ║ the file version
         ╠Allocator══════════╣ 
  8 Byte ║ NextFreeAddr      ║ the next free address
  8 Byte ║ FreeItemAddr      ║ the address to the list with free item node segments
  8 Byte ║ FreeChunkAddr     ║ the address to the list with free chunk node segments
         ╠Statistic══════════╣
  4 Byte ║ Count             ║ the number of terms in the file
         ╠Body═══════════════╣
         ║ HashMap           ║ a hash map in which the data is stored
         ╚~~~~~~~~~~~~~~~~~~~╝
```

Access to the document instances is done via a HashMap, where the document id serves as the key. 

```
         ╔HashMap════════════╗
  4 Byte ║ BucketCount       ║ number of buckets (the next prime number of capacity)
         ╠Buckets════════════╣
         ║ Bucket 0          ║ slot in which items with the same hash value are stored
  n *    ║ Bucket 1          ║
  8 Byte ║~~~~~~~~~~~~~~~~~~~║
         ║~~~~~~~~~~~~~~~~~~~║
         ║ Bucket n-1        ║
         ╠Data═══════════════╣
         ║                   ║ a variable memory area in which the data is stored
         ╚~~~~~~~~~~~~~~~~~~~╝
```

Each bucket contains a pointer to blocks of a list, with the elements of the bucket.

```
         ╔Bucket═════════════╗
  8 Byte ║ ItemAddr          ║ pointer to the address of the first element of a sorted list that has the same hash values (collisions) or 0 if there is no element
         ╚═══════════════════╝
```

The document instances are stored in one or more segments. The size of the segment is fixed and the number of 
segments per record is determined by the size of the compressed document instance. The segment is stored in 
the variable storage area.

```
         ╔Item═══════════════╗
 16 Byte ║ Id                ║ guid of the document item
  4 Byte ║ Length            ║ size of the DataChunk in bytes
256 Byte ║ DataChunk         ║ a memory area in which a part of the element is stored (gzip compressed)
  8 Byte ║ NextChunkAddr     ║ pointer to the address of the next chunk element of a list or 0 if there is no element
  8 Byte ║ SuccessorAddr     ║ pointer to the address of the next bucket element of a sorted list or 0 if there is no element
         ╚═══════════════════╝
```

If the data is larger than what can fit in a chunk, additional chunks are created and the data is divided among 
them. The last chunk may not be completely filled. All chunks are linked in an ordered list.

```
         ╔Chunk══════════════╗
  4 Byte ║ Length            ║ size of the DataChunk in bytes
256 Byte ║ DataChunk         ║ a memory area in which a part of the element is stored (gzip compressed)
  8 Byte ║ NextChunkAddr     ║ pointer to the address of the next chunk element of a list or 0 if there is no element
         ╚═══════════════════╝
```

**Add**: The add function in the `IndexDocumentStore` is designed to permanently store the entire document. To 
efficiently utilize storage space and minimize storage requirements, the object is serialized into a JSON format 
and subsequently compressed. This process ensures efficient use of storage space without compromising the integrity 
or accessibility of the data. Furthermore, this method allows for faster data transmission and enhances the overall 
performance of the `IndexDocumentStore`. Access to the original data can be obtained at any time through 
decompression and deserialization.

```
┌──────────────────────────────┐
│ start                        │
│ ┌────────────────────────────┤
│ │ if !contains(id)           │ look up document id in hash map
│ │ ┌──────────────────────────┤
│ │ │ gzip(data)               │ gzip the data
│ │ │ add item                 │ adding an items segment
│ │ └──────────────────────────┤
│ │ else                       │
│ │ ┌──────────────────────────┤
│ │ │ throw ArgumentException  │
│ │ └──────────────────────────┤
│ │ end if                     │
│ └────────────────────────────┤
│ end                          │
└──────────────────────────────┘
```

**Update**: The update process consists of a combination of delete and add operations. If the data is of 
the same size, the existing item segment is reused. Otherwise, a new item segment is created and used. This 
approach optimizes storage usage and enhances system efficiency by avoiding unnecessary storage allocations.

```
┌──────────────────────────────┐
│ start                        │
│ ┌────────────────────────────┤
│ │ if contains(id)            │ look up document id in hash map
│ │ ┌──────────────────────────┤
│ │ │ delete                   │ delete item
│ │ │ gzip(data)               │ gzip the data
│ │ │ delete item              │ remove the existing item segment
│ │ │ add item                 │ adding the updated item segment
│ │ └──────────────────────────┤
│ │ else                       │
│ │ ┌──────────────────────────┤
│ │ │ add                      │ add item
│ │ └──────────────────────────┤
│ │ end if                     │
│ └────────────────────────────┤
│ end                          │
└──────────────────────────────┘
```

**Remove**: Documents that are no longer needed can be securely removed from the document storage by using 
the delete function. This ensures efficient use of storage and keeps the document storage tidy and 
well-organized.

```
┌──────────────────────────────┐
│ start                        │
│ ┌────────────────────────────┤
│ │ if !contains(id)           │ look up document id in hash map
│ │ ┌──────────────────────────┤
│ │ │ delete item              │ remove the existing item segment
│ │ └──────────────────────────┤
│ │ else                       │
│ │ ┌──────────────────────────┤
│ │ │ throw ArgumentException  │
│ │ └──────────────────────────┤
│ │ end if                     │
│ └────────────────────────────┤
│ end                          │
└──────────────────────────────┘
```

### IndexReverse term
A reverse index is a specialized type of index that allows access to data in reverse order. In the context of 
the `WebIndex`, the reverse index is used for efficient searching of terms. These terms are derived from the 
associated fields, and their values are broken down into tokens, normalized, filtered, and stored in a search 
tree for fast retrieval.

Unlike the general definition of the header, `IndexReverse` has a modified allocator. A separate list is kept 
for each segment type in which the free segments are saved. For faster storage and reuse, insertion and removal 
only ever occurs at the beginning of the list. When there is a new memory request, a free segment can be reused 
without any search effort. Merging segments is not necessary.

```
         ╔Header═════════════╗
  3 Byte ║ "wrt"             ║ identification (magic number) of the file
  1 Byte ║ Version           ║ the file version
         ╠Allocator══════════╣ 
  8 Byte ║ NextFreeAddr      ║ the next free address
  8 Byte ║ FreeTermAddr      ║ the address to the list with free term node segments
  8 Byte ║ FreePostingAddr   ║ the address to the list with free posting node segments
  8 Byte ║ FreePositionAddr  ║ the address to the list with free position segments
         ╠Statistic══════════╣
  4 Byte ║ Count             ║ the number of terms in the file
         ╠Body═══════════════╣
         ║ Term              ║ the root node
         ╚~~~~~~~~~~~~~~~~~~~╝
```

The term structure contains the root node, which in turn manages the term nodes.

```
         ╔Term═══════════════╗
 30 Byte ║ TermNode          ║ the root node
         ╠Data═══════════════╣
         ║                   ║ a variable memory area in which the data is stored
         ╚~~~~~~~~~~~~~~~~~~~╝
```

The tree structure enables efficient search and retrieval of terms. Each node in the tree represents a character 
of the term, and the sequence of characters along the path from the root node to a specific node forms the corresponding 
term. The `TermNode` segments in the data area of the reverse index is organized in such a way that they enable a fast 
and accurate search. A term segment contains important metadata. This includes the frequency of the term’s occurrence and 
a reference to the root of a posting tree, which contains the documents in which the term appears.

```
         ╔TermNode═══════════╗
  2 Byte ║ Character         ║ a character from the term
  8 Byte ║ SiblingAddr       ║ address of the first sibling node or 0 if no sibling node exists
  8 Byte ║ ChildAddr         ║ address of the first child node or 0 if not present
  4 Byte ║ Fequency          ║ the number of times the term is used 
  8 Byte ║ PostingAddr       ║ address of the root of the posting tree or 0 if no document holds the term
         ╚═══════════════════╝
```

The posting node segment is designed as a self-balancing binary tree (AVL tree) and contains the ids of the documents 
that belong to a term. Document ids arrive in insertion order, which for sequential ids would degrade a plain binary 
tree to a list; every insert and removal therefore restores the AVL invariant, so the search path for a document is 
bounded by about 1.44 log2(n). The height of the subtree is stored in the node, because deriving it would mean walking 
the subtree on every insert. For each document, the posting node segment refers to the position information that 
indicates where the term is located in the document. The posting segment is stored in the variable memory area of the 
inverted index.

```
         ╔TermPostingNode════╗
 16 Byte ║ Id                ║ guid of the document item
  8 Byte ║ LeftAddr          ║ pointer to the address of the left child or 0 if there is no element exists
  8 Byte ║ RightAddr         ║ pointer to the address of the right child or 0 if there is no element exists
  8 Byte ║ PositionAddr      ║ adress of the first position element of a sorted list or 0 if there is no element exists
  1 Byte ║ Height            ║ the height of the subtree rooted at this node (1 for a leaf)
         ╚═══════════════════╝
```

The position segments form a linked list containing the position information of the associated terms. The position of a term 
refers to its original occurrence in the field value of a document. Each position segment has a fixed size and is created in 
the variable data area of the reverse index. This structure allows for efficient searching and retrieval of terms based on their 
position in the documents.

```
         ╔Position═══════════╗
  4 Byte ║ Position          ║ the position
  8 Byte ║ SuccessorAddr     ║ pointer to the address of the next element of a sorted list or 0 if there is no element exists
         ╚═══════════════════╝
```

**Add**: The procedure for adding terms from an 'IndexField' and saving references to the document with its position within 
the document is as follows:

```
┌──────────────────────────────┐
│ start                        │
│ ┌────────────────────────────┤
│ │ loop over terms            │ retrieve all terms from the new IndexField
│ │ ┌──────────────────────────┤
│ │ │ tn := gettermnode(term)  │
│ │ │ if tn != null            │
│ │ │ ┌────────────────────────┤
│ │ │ │ p := getposting(id)    │
│ │ │ │ if p != null           │
│ │ │ │ ┌──────────────────────┤
│ │ │ │ │ add position         │ add position associated with the existing posting
│ │ │ │ └──────────────────────┤
│ │ │ │ else                   │
│ │ │ │ ┌──────────────────────┤
│ │ │ │ │ add posting          │ add posting with the document id
│ │ │ │ │ ┌────────────────────┤
│ │ │ │ │ │ add position       │ add position associated with the new posting
│ │ │ │ └─┴────────────────────┤
│ │ │ │ end if                 │
│ │ │ └────────────────────────┤
│ │ │ else                     │
│ │ │ ┌────────────────────────┤
│ │ │ │ add term node          │ add new term node
│ │ │ │ ┌──────────────────────┤
│ │ │ │ │ add posting          │ add posting with the document id
│ │ │ │ │ ┌────────────────────┤
│ │ │ │ │ │ add position       │ add position associated with the new posting
│ │ │ └─┴─┴────────────────────┤
│ │ │ end if                   │
│ │ └──────────────────────────┤
│ │ end loop                   │
│ └────────────────────────────┤
│ end                          │
└──────────────────────────────┘
```

**Update**: Updating an `IndexField` in a document is done by determining the difference between the saved and changed 
terms. All postings (including positions) will be deleted if they no longer exist in the changed `IndexField`. At the 
same time, new postings (including positions) are created for terms that were not included in the original `IndexField`.

```
┌──────────────────────────────┐
│ current                      │
│                              │
│ to delete =        ┌─────────┼─────────────────┐
│ current\changed    │         │         changed │
└────────────────────┼─────────┘                 │
                     │                  to add = │
                     │           changed\current │
                     └───────────────────────────┘
```

This results in the following process:

```
┌──────────────────────────────────┐
│ start                            │
│ ┌────────────────────────────────┤
│ │ deleteTerms := current\changed │
│ │ addTerms := changed\current    │
│ │ ┌──────────────────────────────┤
│ │ │ loop over deleteTerms        │
│ │ │ ┌────────────────────────────┤
│ │ │ │ delete posting             │ remove all postings with the document id
│ │ │ │ ┌──────────────────────────┤
│ │ │ │ │ delete position          │ remove all positions associated with the deleted postings
│ │ │ └─┴──────────────────────────┤
│ │ │ end loop                     │
│ │ └──────────────────────────────┤
│ │ ┌──────────────────────────────┤
│ │ │ loop over addTerms           │
│ │ │ ┌────────────────────────────┤
│ │ │ │ add posting                │ add posting with the document id
│ │ │ │ ┌──────────────────────────┤
│ │ │ │ │ add position             │ add position associated with the posting
│ │ │ └─┴──────────────────────────┤
│ │ │ end loop                     │
│ └─┴──────────────────────────────┤
│ end                              │
└──────────────────────────────────┘
```

**Remove**: The removal of an IndexField from a reverse index is carried out according to the following procedure:

```
┌──────────────────────────────┐
│ start                        │
│ ┌────────────────────────────┤
│ │ loop over terms            │ retrieve all terms from the stored IndexField
│ │ ┌──────────────────────────┤
│ │ │ loop over termnode(term) │ retrieve all TermNodes that correspond to the term
│ │ │ ┌────────────────────────┤
│ │ │ │ delete posting         │ remove all postings with the document id
│ │ │ │ ┌──────────────────────┤
│ │ │ │ │ delete position      │ remove all positions associated with the deleted postings
│ │ │ └─┴──────────────────────┤
│ │ │ end loop                 │
│ │ └──────────────────────────┤
│ │ end loop                   │
│ └────────────────────────────┤
│ end                          │
└──────────────────────────────┘
```

### IndexReverse numeric
Unlike reverse indices based on terms, the reverse index based on numerical values offers significant advantages when 
indexing numerical data. The management structures for numerical reverse indices differ substantially: Instead of a term 
tree, a balanced binary tree is used, in which each node contains the complete numerical value. This structure enables 
more efficient management and faster search for numerical values. Balanced binary trees ensure that the tree height remains 
logarithmic, allowing for quick search, insert, and delete operations. This method offers clear performance advantages in 
processing and managing numerical data compared to term-based trees.

```
         ╔Header═════════════╗
  3 Byte ║ "wrn"             ║ identification (magic number) of the file
  1 Byte ║ Version           ║ the file version
         ╠Allocator══════════╣ 
  8 Byte ║ NextFreeAddr      ║ the next free address
  8 Byte ║ FreeTermAddr      ║ the address to the list with free term node segments
  8 Byte ║ FreePostingAddr   ║ the address to the list with free posting node segments
  8 Byte ║ FreePositionAddr  ║ the address to the list with free position segments
         ╠Statistic══════════╣
  4 Byte ║ Count             ║ the number of terms in the file
         ╠Body═══════════════╣
         ║ Numeric           ║ the root node
         ╚~~~~~~~~~~~~~~~~~~~╝
```

The numeric structure contains the root node, which in turn manages the numeric nodes.

```
         ╔Numeric════════════╗
 45 Byte ║ NumericNode       ║ the root node
         ╠Data═══════════════╣
         ║                   ║ a variable memory area in which the data is stored
         ╚~~~~~~~~~~~~~~~~~~~╝
```

The tree structure enables efficient search and retrieval of numeric values by using a balanced binary tree to store the 
values. Each node has a pointer to a posting tree where the document ids of the associated documents are stored.

```
         ╔NumericNode════════╗
 16 Byte ║ Value             ║ the numeric value of the node
  8 Byte ║ LeftAddr          ║ address of the left child node or 0 if no left child node exists
  8 Byte ║ RightdAddr        ║ address of the right child node or 0 if not right child node exists
  4 Byte ║ Frequency         ║ the number of documents that hold the value
  8 Byte ║ PostingAddr       ║ address of the root of the posting tree or 0 if no document holds the value
  1 Byte ║ Height            ║ the height of the subtree rooted at this node (1 for a leaf)
         ╚═══════════════════╝
```

The value tree balances itself like the posting tree, so the height is stored in the node for the same reason: a tree
opened again has to know the heights of its nodes to keep balancing on the next insert.

The posting node segment is designed as a self-balancing binary tree (AVL tree), like the posting tree of a term, and 
contains the ids of the documents that carry the value. A field holds a single number, so a numeric index stores no 
positions at all - neither the value node nor its posting nodes record where in a document the value occurs, and there 
are no position segments in a `wrn` file. The posting segment is stored in the variable memory area of the inverted index.

```
         ╔NumericPostingNode═╗
 16 Byte ║ Id                ║ guid of the document item
  8 Byte ║ LeftAddr          ║ pointer to the address of the left child or 0 if there is no element
  8 Byte ║ RightAddr         ║ pointer to the address of the right child or 0 if there is no element
  1 Byte ║ Height            ║ the height of the subtree rooted at this node (1 for a leaf)
         ╚═══════════════════╝
```

## Indexing
Indexing is a crucial process that enables quick information retrieval. The index is created from the values of
the document fields. This index is stored on the file system and is updated whenever a document value is added or 
changed. Sometimes it is necessary to manually regenerate the index, for example, when a new document field is added 
or when the index is lost or damaged. The reindexing deletes all indexes and recreates them.

```csharp
public class Greetings : IIndexItem
  [IndexIgnore]
  public Guid Id { get; set; }
  
  public string Text { get; set; }
}
 
// somewhere in the code...
IndexManager.Create<Greetings>(CultureInfo.GetCultureInfo("en"), IndexType.Storage);

var greetings = new []
{
    new Greetings { Id = new Guid("b2e8a5c3-1f6d-4e7b-9e1f-8c1a9d0f2b4a"), Text = "Hello Helena!"},
    new Greetings { Id = new Guid("c7d8f9e0-3a2b-4c5d-8e6f-9a1b0c2d4e5f"), Text = "Hello Helena and Helge!"}
};

IndexManager.ReIndex(greetings);
```

From the data of the example, the following term tree results:

```
┌Term: 23┐
│ null   │ root
│ 0      │ 
│ 53     │────►┌Term: 53┐
│ 0      │     │ 'h'    │ first letter from helge and helena
│ 0      │     │ 0      │
└────────┘     │ 83     │────►┌Term: 83┐
               │ 0      │     │ 'e'    │ second letter from helge and helena
               │ 0      │     │ 0      │
               └────────┘     │ 113    │────►┌Term:113┐
                              │ 0      │     │ 'l'    │ third letter from helge and helena
                              │ 0      │     │ 0      │
                              └────────┘     │ 321    │────►┌Term:143┐
                                             │ 0      │     │ 'e'    │ fourth letter from helena
                                             │ 0      │  ┌──│ 321    │
                                             └────────┘  │  │ 173    │────►┌Term:173┐
                                                         │  │ 0      │     │ 'n'    │ fifth letter from helena
                                                         │  │ 0      │     │ 0      │
                                       ┌Term:321┐◄───────┘  └────────┘     │ 203    │────►┌Term:203┐
                                       │ 'g'    │ fourth letter from helge │ 0      │     │ 'a'    │ sixth letter from helena
                                       │ 0      │                          │ 0      │     │ 0      │
                                       │ 351    │────►┌Term:351┐           └────────┘     │ 0      │
                                       │ 0      │     │ 'e'    │ fifth letter from helge  │ 2      │
                                       │ 0      │     │ 0      │                        ┌─│ 233    │
                                       └────────┘     │ 0      │                        │ └────────┘
                                                      │ 1      │                        │
                                                    ┌─│ 381    │                        │
                                                    │ └────────┘                        ▼
                                                    ▼                                  ┌Post:233┐
                                                   ┌Post:381┐                          │ 'b2..' │
                                                   │ 'c7..' │                          │ 0      │
                                                   │ 0      │                          │ 277    │────►┌Post:277┐
                                                   │ 0      │           ┌Pos: 265┐◄────│ 265    │     │ 'c7..' │
                                    ┌Pos: 413┐◄────│ 413    │           │ 1      │     └────────┘     │ 0      │
                                    │ 3      │     └────────┘           │ 0      │                    │ 0      │
                                    │ 0      │                          └────────┘                    │ 309    │────►┌Pos: 309┐
                                    └────────┘                                                        └────────┘     │ 1      │
                                                                                                                     │ 0      │
                                                                                                                     └────────┘
```

# WQL
The WebExpress Query Language (WQL) is a query language that filters and sorts of a given 
amount of data from the reverse index. A statement of the query language is usually sent 
from the client to the server, which collects, filters and sorts the data in the reverse 
index and sends it back to the client. The following BNF is used to illustrate the grammar:

```
<WQL>                      ::= <Filter> <Order> <Partitioning> | ε
<Filter>                   ::= <OrFilter> | ε
<OrFilter>                 ::= <AndFilter> | <OrFilter> <OrOperator> <AndFilter>
<AndFilter>                ::= <NotFilter> | <AndFilter> <AndOperator> <NotFilter>
<NotFilter>                ::= "not" <NotFilter> | <PrimaryFilter>
<PrimaryFilter>            ::= "(" <OrFilter> ")" | <Condition>
<OrOperator>               ::= "or" | "||"
<AndOperator>              ::= "and" | "&"
<Condition>                ::= <Operand> <BinaryOperator> <Parameter> <ParameterOptions> | <Operand> <SetOperator> "(" <Parameter> <ParameterNext> ")" | <Operand> <SetOperator> <Function> | <Operand> <RangeOperator> <Parameter> "and" <Parameter> | <HistoryCondition>
<HistoryCondition>         ::= <Attribute> <HistoryOperator> <Parameter> <HistoryQualifiers> | <Attribute> <HistorySetOperator> "(" <Parameter> <ParameterNext> ")" <HistoryQualifiers> | <Attribute> "changed" <HistoryQualifiers>
<HistoryOperator>          ::= "was" | "was not"
<HistorySetOperator>       ::= "was in" | "was not in"
<HistoryQualifiers>        ::= <HistoryQualifier> <HistoryQualifiers> | ε
<HistoryQualifier>         ::= "after" <Parameter> | "before" <Parameter> | "during" "(" <Parameter> "," <Parameter> ")" | "by" <Parameter>
<Operand>                  ::= <Attribute> | <Function>
<Attribute>                ::= <Name> | <Name> "." <Attribute>
<Parameter>                ::= <Function> | <Literal> | <Attribute>
<Literal>                  ::= <DoubleValue> | "null" | "true" | "false" | """ <QuotedValue> """ | "'" <QuotedValue> "'" | <StringValue>
<ParameterOptions>         ::= <ParameterFuzzyOptions> | <ParameterDistanceOptions> | <ParameterFuzzyOptions> <ParameterDistanceOptions> | <ParameterDistanceOptions> <ParameterFuzzyOptions> | ε
<ParameterFuzzyOptions>    ::= "~" <Number>
<ParameterDistanceOptions> ::= ":" <Number>
<Function>                 ::= <Name> "(" <Parameter> <ParameterNext> ")" | <Name> "(" ")"
<ParameterNext>            ::= "," <Parameter> <ParameterNext> | ε
<BinaryOperator>           ::= "=" | ">" | "<" | ">=" | "<=" | "!=" | "~" | "!~" | "is" | "is not" | "starts with" | "ends with" | "contains"
<SetOperator>              ::= "in" | "not in"
<RangeOperator>            ::= "between" | "not between"
<Order>                    ::= "order" "by" <Attribute> <DescendingOrder> <OrderNext> | ε
<OrderNext>                ::= "," <Attribute> <DescendingOrder> <OrderNext> | ε
<DescendingOrder>          ::= "asc" | "desc" | ε
<Partitioning>             ::= <Partitioning> <Partitioning> | <PartitioningOperator> <Number> | ε
<PartitioningOperator>     ::= "take" | "skip"
<Name>                     ::= [A-Za-z_][A-Za-z0-9_]+
<StringValue>              ::= [A-Za-z0-9_@<>=~$%/!+.,;:\-]+
<QuotedValue>              ::= any characters, the enclosing quotation mark written twice
<DoubleValue>              ::= [+-]?[0-9]*[.]?[0-9]+
<Number>                   ::= [0-9]+
```

## Operator precedence
`not` binds strongest, followed by `and` (or `&`) and finally `or` (or `||`). A chain of the 
same operator is grouped from the left, and parentheses override the precedence:

```wql
Text ~ 'a' or Text ~ 'b' and Active = true      -- Text ~ 'a' or (Text ~ 'b' and Active = true)
not Active = true and Number > 3                -- (not Active = true) and Number > 3
Number = 1 or Number = 2 or Number = 3          -- (Number = 1 or Number = 2) or Number = 3
```

The `and` between the bounds of `between` belongs to the condition and is not a logical 
operator, so `Number between 3 and 6 and Active = true` combines a range with a second 
condition.

## Literals
Every literal is typed against the attribute it is compared with. The conversion is the 
same in both execution paths, and a conversion that would lose information is reported as 
an error instead of being rounded.

| Literal                       | Example                         | Meaning
|-------------------------------|---------------------------------|------------------------------------------------
| Number                        | `5`, `-4`, `12.5`               | A number, converted into the numeric type of the attribute. `5.5` cannot be compared with an integer, and `1.00000000000000001` not with a `double`, which cannot hold it. The decimal separator is the point in every culture; a comma separates tokens. A number in quotes (`'12,5'`) is read in the parser's culture.
| Quoted string                 | `'lorem'`, `"lorem"`            | Always a string, also `'null'` or `'true'`. The enclosing quotation mark is written twice inside: `'O''Brien'`.
| Unquoted word                 | `lorem`                         | A string - unless the word is `null`, `true` or `false`, or names an attribute.
| `null`                        | `Text is null`                  | The absence of a value.
| `true`, `false`               | `Active = true`                 | Boolean values.
| Attribute                     | `Number > Optional`             | The value of another attribute of the same item.

Strings are converted into the type of the attribute where needed: dates and times are 
written as text (`Date > '2024-01-31'`, or culture-independent with `date('2024-01-31')`), 
enumerations by the name of a member or its number (`State = Closed`, `State = 2`), Guids as 
text. The supported target types are strings, all numeric types including their nullable 
forms and `decimal`, `bool`, `DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly`, `TimeSpan`, 
`Guid`, `char` and enumerations.

## References
A path follows the properties of the item into the objects it references, at any depth
(`Address.City`, `Parent.Owner.Name`). A path that ends in such an object compares as the
property its type marks with `[WqlText]`, usually the one its `ToString` returns, so the
common case needs no path into it:

```csharp
public class Workspace
{
    [WqlText]
    public string Name { get; set; }

    public override string ToString() => Name;
}
```

```wql
Workspace ~ 'inventory'           -- compares Workspace.Name
Workspace.Key = 'INV'             -- a path into the object still reaches every property
order by Workspace                -- sorts by Workspace.Name
```

The statement keeps the attribute as written (`Workspace`); its type is that of the marked
property, which decides the operators and literals. The property is read, not `ToString`, so a
query provider such as Entity Framework translates the condition. A missing object counts as
null, as on every path. A type marks at most one property (the first one declared counts), one
also marked with `[WqlIgnore]` does not count, and the mark is followed one step only. An object
whose type marks no property is no text: `~` on it is refused with `wql.text_required`.

## Conditions

| Operator                       | Meaning
|--------------------------------|------------------------------------------------------------------
| `=`                            | Equality. On a text attribute, the value is searched as a phrase (see term modifiers).
| `!=`                           | The complement of `=`.
| `<`, `<=`, `>`, `>=`           | Ordering. Text is ordered without regard to case.
| `~`                            | Word search on a text attribute (see term modifiers).
| `!~`                           | The complement of `~`.
| `is`, `is not`                 | Tests for `null` on every attribute and for `true` or `false` on a boolean one.
| `in`, `not in`                 | Equality with any of the listed values; on a text attribute each value is a phrase.
| `between`, `not between`       | A range whose bounds are both included: `Price between 10 and 20`.
| `starts with`, `ends with`, `contains` | Tests a text for characters at its beginning, its end or anywhere, also inside a word, without regard to case.

```wql
Price between 10 and 20 and not State = Closed
Name starts with 'Ann' or Mail ends with '.org'
Description !~ 'draft' and Date >= date('2024-01-01')
```

## Null
Null follows the rules of nullable values in C#:

- Two nulls are equal, and null differs from every value. `is null` is the clear way to ask 
  for missing values.
- An ordering comparison involving null is false, and so are `between`, `starts with`, 
  `ends with` and `contains`. A text search never matches a text that is null.
- The negating conditions are complements and therefore keep the items whose value is null: 
  `Optional != 5`, `Optional not in (1, 2)`, `Optional not between 1 and 5`, `Text !~ 'lorem'` 
  and `not Optional > 3` all include the items without a value.
- A missing object on the path of a nested attribute counts as null, so 
  `Address.City is null` holds for an item without address, and neither a filter nor a sort 
  fails on such an item. In ascending order, null comes first.

## Errors
The parser never throws. A syntax error and every semantic error is returned as part of the 
statement, with the position and length of the token in error, and its message is a key of 
the internationalization files. Besides syntax errors, the following is reported:

- an attribute the index item does not have, in the filter as well as in the sort order;
  a property marked with `[WqlIgnore]`, or any path through it, counts as not existing, as
  does a path into a registered attribute that names no member,
- a literal that cannot be converted into the type of its attribute,
- a similarity or distance on an operator that is no text search,
- a value other than `null`, `true` or `false` after `is` and `is not`,
- a text operator such as `~` or `contains` on an attribute that is no text,
- a function called with too few or too many arguments.

A statement with errors cannot be executed: `Apply()` and `ToQuery()` throw an 
`InvalidOperationException`, and `IndexManager.Retrieve` returns an empty result.

## Limits
A statement usually comes from a search field or a query parameter, that is from the network.
The parser descends recursively, and so do the evaluation and the translation of the parsed
tree; a stack overflow cannot be caught in .NET and ends the whole server process. The parser
therefore refuses a statement beyond the following limits with an ordinary error, before the
recursive descent starts. `Parse` and `Analyze` apply them alike.

| Property              | Default | Error key             | Bounds
|-----------------------|---------|-----------------------|-------------------------------------------------------
| `MaxInputLength`      | 16384   | `wql.too_long`        | the characters of the statement
| `MaxNestingDepth`     | 32      | `wql.too_deep`        | nested parentheses: groups, function calls, value lists
| `MaxLogicalOperators` | 256     | `wql.too_complex`     | `and`, `or`, `not` (`&`, `||`); a chain is as deep as it is long

The content of a quoted value is data and counts against none of them. An application that needs
longer statements - a long `in` list, say - raises the limit on the parser it creates.
Keywords are matched independently of the current culture, so `IN` and `IS` are recognized
under a Turkish culture as well.

## Execution paths
A statement can be executed in two ways, which return the same items:

- **The index path** (`Apply()`, `IndexManager.Retrieve()`) evaluates every condition on its 
  own and combines the results. Each condition decides whether the reverse index of its 
  attribute answers the question exactly: text conditions (`=`, `!=`, `~`, `!~`, `in`, 
  `not in`) on a term index, comparisons and ranges of numbers on a numeric index, and the 
  equality of booleans on a term index. Every other condition scans the document store with 
  the same compiled predicate that `ToQuery()` creates - ordering comparisons of dates, texts 
  and booleans, the equality of dates, Guids and enumerations, `null` tests, the substring 
  conditions, and every condition with a function on the left-hand side or an attribute as 
  parameter. A condition retrieves its matches without the result limit of the reverse 
  index, so that combinations and complements stay exact for more than 10,000 hits.
- **The query path** (`ToQuery()`) creates an expression tree for an `IQueryable` whose 
  provider runs it in memory, such as LINQ to Objects. The text conditions are evaluated by 
  the `WqlTextMatcher`, which reproduces the text contract of the index: the same tokenizer, 
  lower case without diacritics, phrases, distances, wildcards and similarity. Stemming, stop 
  words, synonyms and the correction of misspellings belong to the analyzer of an index and 
  are not reproduced, so a query that depends on them can differ: in the index, `houses` also 
  finds `house`, and a stop word such as `hello` is not found at all. A provider that 
  translates the tree, such as Entity Framework, cannot translate the matcher nor the string 
  comparisons that ignore case and rejects such a query.

For a database, `ToQuery(WqlQueryMode.Translatable)` rewrites the tree into null tests, 
`ToLower`, `Contains`, `StartsWith`, `EndsWith` and `string.Compare`, which such providers 
translate into SQL. A text search then demands that the text contains every word - or every 
part of a word between its wildcards - without regard to case, one `LIKE` per word. This 
selects a superset of the exact result: order, distance, word boundaries and similarity are 
not checked (a fuzzy search only excludes `null`), and whether diacritics are ignored depends 
on the collation of the database. A negated text search (`!=`, `!~`, `not in`) accordingly 
selects a subset. A text search whose words come from a function or another attribute, and 
the comparisons of functions, stay evaluated in memory and cannot be translated. A provider 
that builds its own conditions finds the folded words of a text search, wildcards included, 
in `WqlTextMatcher.Terms`. The REST endpoints of WebExpress.WebApp (`RestApiTable`, `RestApiList`
and the others) build their query in `Exact` mode; an endpoint backed by a database overrides
`protected virtual WqlQueryMode QueryMode` to return `Translatable`.

`skip` and `take` form one window, merged in the order they are written, and both paths 
apply this window: `skip 5 take 10` returns the items 6 to 15, `take 10 skip 5` the items 6 
to 10. Without `order by`, the order of the result follows its source, which differs between 
both paths; a stable page therefore needs an `order by` that orders every item. A statement that searches a
text is ordered by relevance where the application registered a ranking, see [Relevance](#relevance).

## Term modifiers
Term modifiers in WQL are special characters or combinations of characters that serve to 
modify search terms, thus offering a wide range of search possibilities. The use of term 
modifiers can contribute to improving the efficiency and accuracy of the search. They can 
be used to find exact matches for phrases, to search for terms that match a certain pattern, 
to search for terms that are similar to a certain value, and to search for terms that are 
near another term. Term modifiers are an essential part of WQL and contribute to increasing 
the power and flexibility of the search. They allow users to create customized search queries 
tailored to their specific requirements. It is important to note that all queries are case-
insensitive. This means that the case is not considered in the search, which simplifies the 
search and improves user-friendliness. The options for similarity and distance apply to the 
text searches `=`, `!=`, `~` and `!~` on text attributes only. They may follow in either order
(`~80 :2` or `:2 ~80`), each at most once.

**Phrase search (exact word sequence)**

Phrase search allows users to retrieve content from documents that contain a specific order 
and combination of words defined by the user. With phrase search, only records that contain 
the expression in exactly the searched order are returned. For this, the position information 
of the reverse index is used. A distance loosens the phrase: each word may then stand up to that 
many positions further behind the previous one than in the query.

```wql
Description = 'lorem ipsum'
Description = 'lorem ipsum' :1
```

**Proximity search**

A proximity search looks for documents where two or more separately matching terms occur within a 
certain distance of each other. The distance is determined by the number of intervening words. Proximity 
search goes beyond simple word matching by adding the constraint of proximity. By limiting proximity, 
search results can be avoided where the words are scattered and do not cohere. Each word has to 
occur within the distance of the previous one; every occurrence of a word is considered, so a 
document matches as soon as one arrangement of its words fits. The basic linguistic 
assumption of proximity search is that the proximity of words in a document implies a relationship 
between the words.

```wql
Description ~ 'lorem ipsum' :2
```

**Wildcard search**

A wildcard search is an advanced search technique used to maximize search results. Wildcards are used in search terms to represent 
one or more other characters.

- An asterisk `*` can be used to specify any number of characters.
- A question mark `?` can be used to represent a single character anywhere in the word. It is 
most useful when there is variable spellings for a word and you want to search all variants 
at once.

```wql
Description ~ '?orem'
Description ~ 'ips*'
```

**Fuzzy search**
Fuzzy search is used to find matches in texts that are not exact, but only approximate. The number 
is the minimum similarity in percent: from 1 to 99 every indexed word at least that similar to a 
search word counts as a match, 0 and 100 match exactly. A value above 100 is rejected as a syntax 
error. The similarity applies to every word of the query, also when it is combined with a distance.

```wql
Description ~ 'house' ~80
Description ~ 'lorem ipsum' ~80 :2
```

**Word search**

Word search is the search for specific terms in a document, regardless of their capitalization 
or position. This concept is particularly useful when searching for specific terms in a document 
without having to pay attention to their exact spelling or occurrence in the document. It enables 
efficient searches for specific terms. `!~` returns the documents that do not contain the words.

```wql
Description ~ 'lorem ipsum'
Description !~ 'draft'
```

## WQL functions
The WebExpress Query Language (WQL) offers a set of functions that allow data to be processed and retrieved 
in versatile and specific ways. A function may stand on either side of a condition, its arguments may be 
literals, attributes or further functions, and its value is computed when the query runs:

| Function      | Arguments                  | Description
|---------------|----------------------------|-------------------------------------------------------------
| `now()`       | -                          | Returns the current date and time.
| `day()`       | `[n]`                      | Returns the current date, optionally shifted by n days.
| `year()`      | `[n]`                      | Returns the current year, optionally shifted by n years.
| `month()`     | `[n]`                      | Returns the current month, optionally shifted by n months.
| `date()`      | `text`                     | Reads a date in ISO 8601 form, such as `'2024-01-31'` or `'2024-01-31T12:00'`; any other form yields null.
| `dateadd()`   | `unit, n, date`            | Shifts a date by n units (truncated to an integer); the unit is `year`, `month`, `day`, `hour`, `minute` or `second`.
| `datediff()`  | `unit, start, end`         | Counts the unit boundaries crossed from start to end, as SQL does: from 31 December to 1 January is one year.
| `yearof()`    | `date`                     | Returns the year of a date.
| `monthof()`   | `date`                     | Returns the month of a date.
| `dayof()`     | `date`                     | Returns the day of the month of a date.
| `len()`       | `text`                     | Returns the length of a text; null has the length 0.
| `upper()`     | `text`                     | Converts a text to upper case.
| `lower()`     | `text`                     | Converts a text to lower case.
| `trim()`      | `text`                     | Removes leading and trailing whitespace from a text.
| `concat()`    | `text, ...`                | Joins its arguments; null contributes nothing.
| `replace()`   | `text, search, replacement`| Replaces every occurrence of the search text, without regard to case.
| `substring()` | `text, start, [length]`    | Returns a part of a text; the position counts from 1 as in SQL.
| `coalesce()`  | `value, value, ...`        | Returns the first argument that is not null.
| `nullif()`    | `value, value`             | Returns null if both arguments are equal, otherwise the first one.
| `abs()`       | `n`                        | Returns the absolute value of a number.
| `round()`     | `n, [digits]`              | Rounds a number to the given decimal places; a midpoint is rounded away from zero.
| `floor()`     | `n`                        | Rounds a number down to the next integer.
| `ceil()`      | `n`                        | Rounds a number up to the next integer.

Arguments that do not fit a function, such as a text that is no date, make it return null, which no 
comparison except `is null` matches; only `len()` counts null as 0, and `day()`, `month()` and `year()` 
treat a missing offset as no shift. An offset that leaves the calendar (or, for `year()`, the range of
an integer) makes them return null as well; written as a constant, such as `month(1000000)`, it is a
parse error. Here are some examples:

```wql
Date >= day(-3)
len(trim(Name)) > 3
coalesce(Nickname, '') = ''
datediff('day', Created, now()) > 30
yearof(Date) = 2024 and monthof(Date) between 1 and 3
```

A condition with a function on the left-hand side, or with an argument that refers to an attribute, is 
evaluated item by item, also in the index path.

Custom functions derive from `WqlExpressionNodeFilterFunctionScalar<TIndexItem>`. The single method 
`Evaluate` computes the value for both execution paths, the constructor declares the smallest and the 
largest number of arguments, which the parser checks, and `ReturnType` names the type of the value:

```csharp
public class WqlExpressionNodeFilterFunctionInitials<TIndexItem> : WqlExpressionNodeFilterFunctionScalar<TIndexItem>
    where TIndexItem : IIndexItem
{
    public override Type ReturnType => typeof(string);

    public WqlExpressionNodeFilterFunctionInitials()
        : base("initials", 1, 1)
    {
    }

    protected override object Evaluate(IReadOnlyList<object> arguments)
    {
        return ToText(Argument(arguments, 0))?
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Aggregate("", (initials, word) => initials + word[0]);
    }
}
```

Functions written against the original contract, which implement `Execute` and `ToExpression` of 
`WqlExpressionNodeFilterFunction<TIndexItem>` themselves, keep working and accept any number of 
arguments. A function is registered in the `IndexManager`, as a closed type with
`RegisterWqlFunction<MyFunction<Issue>>()`, which serves the statements over `Issue` only, or as an open
generic type with `RegisterWqlFunction(typeof(MyFunction<>))`, which is closed with the item type of
every parser its constraints admit.

### Set functions
A function whose value is a set of values, such as the groups of the current user, derives from
`WqlExpressionNodeFilterFunctionSet<TIndexItem>` and computes the values in `EvaluateSet`. It stands
where the list of `in` and `not in` stands, alone or among further values, whose list its values join:

```wql
Team in currentGroups()
Team not in currentGroups()
Team in ('Ops', currentGroups())
```

Each value is compared as a literal of the list would be: on a text attribute as a phrase, otherwise
by equality, converted into the type of the attribute; a value that does not convert equals nothing,
and an empty set adds no value, so `in` matches nothing and `not in` everything. Anywhere else, on
either side of a comparison or as an argument of another function, the call is the parse error
`wql.function_set_misplaced`. The values are computed when the query runs; the index answers each of
them like a literal. A translatable query computes them, and the words of a text search for the value of
any function that reads nothing of the item, when it is built (`ToQuery(WqlQueryMode.Translatable)`),
so a database receives constants. The lookahead offers a set function after `in` and `not in`, as an
expression of type `WqlExpressionType.SetFunction`, where one is registered; the names are listed by
`SetFunctionNames`.

```csharp
public class WqlExpressionNodeFilterFunctionWeekdays<TIndexItem> : WqlExpressionNodeFilterFunctionSet<TIndexItem>
    where TIndexItem : IIndexItem
{
    public WqlExpressionNodeFilterFunctionWeekdays()
        : base("weekdays", 0, 0)
    {
    }

    protected override IEnumerable<object> EvaluateSet(IReadOnlyList<object> arguments)
    {
        return ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday"];
    }
}
```

### Predicate functions
A scalar function computes a value that a condition compares. Set membership, such as "below this page" or
"in this sprint", is no comparison of a value, so a predicate function stands for a whole condition:
`within("SD-12")`, `within("SD-12") and state = 'open'`, `not within("SD-12")`. A predicate is
registered as an instance, because it may bind state computed ahead, such as a set of ids or a key range, and
it is bound once per parse with the values of its arguments, which have to be constants:

```csharp
var parser = new WqlParser<Issue>();
parser.RegisterPredicate(new WqlPredicate<Issue>("within", arguments =>
{
    var ids = Hierarchy.Below((string)arguments[0]).ToList();

    return x => ids.Contains(x.Id);
}));
```

A class implements `IWqlPredicate<TIndexItem>` instead, with `Name` and `Bind(arguments)`. The
bound expression runs in memory, in the index path (item by item) and, for a translatable query, in a
database query provider. A predicate meant for all three keeps to what the provider can translate, such
as the `Contains` of a list of ids.

A predicate whose condition is a set of ids implements `IWqlIdPredicate<TIndexItem>` with
`BindIds(arguments)`, or is registered as a `WqlIdPredicate<TIndexItem>`. The index then answers the call
with the set itself instead of reading and testing every item, and a query receives the `Contains` of
the ids. Ids that no item carries match nothing:

```csharp
parser.RegisterPredicate(new WqlIdPredicate<Issue>("within", arguments => Hierarchy.Below((string)arguments[0])));
```

The arguments arrive as constants: a string as `string`, a whole number as `long`, any other number as
`decimal`, `true` and `false` as `bool`, `null` as null and a function such as `today()` as its result,
computed from the exact arguments as written. A malformed call among the arguments, such as `len()`, is
refused as anywhere else before the predicate is bound.
A narrower number is read with `Convert.ToInt32(arguments[0])`, since an unboxing cast fails. A call that
passes an attribute is a parse error, and so is a call the predicate cannot bind: it throws an
`ArgumentException`, or fails reading its arguments with an invalid cast, a format or overflow error, a
missing key or a missing index. Any other exception, such as the timeout of a lookup, is no fault of the
statement: `Parse` passes it on as a `WqlPredicateException` with the original as inner exception, rather
than reporting an error that would read as an empty result.

A predicate that knows what is wrong says so with a `WqlPredicateArgumentException(messageKey, values)`,
which is an `ArgumentException`: its message replaces the general `wql.predicate_failed` as the `Message`
of the error, and `WqlExpressionError.Arguments` carries the values its placeholders stand for.

An argument may also be a condition over the items, where the predicate accepts one
(`AcceptsSubquery(index)`, or the third parameter of `WqlPredicate` and `WqlIdPredicate`). The call then
receives a `WqlSubquery<TIndexItem>`, which `ToQuery(mode)` and `ToExpression(mode)` turn into what the
predicate asks its items with:

```csharp
parser.RegisterPredicate(new WqlIdPredicate<Issue>("linkedWith", arguments =>
    Links.Of(((WqlSubquery<Issue>)arguments[0]).ToQuery(WqlQueryMode.Translatable)), index => index == 0));

parser.Parse("linkedWith(state = 'open' and within('SD-12'), 'blocks')");
```

A quoted text, a number, a single word and a function call standing alone stay values at such a position.
A semantic error within the condition refuses the whole statement, and the predicate is not asked. The
limits of the statement (`MaxNestingDepth`, `MaxLogicalOperators`) count the condition in.

`Analyze` reads the syntax only and binds no predicate, since a prompt analyses the statement after every
key; whether a predicate knows its arguments is told by `Parse`.

A statement prints a call as written, `within('SD-12')`, in a form the parser reads back. The name of a
predicate has the form of an attribute name and may not be the name of a scalar function, which the
predicate would hide; registering such a name throws, and so does registering a function under the
name of a predicate. Registering a predicate name again replaces the predicate, `RemovePredicate(name)`
removes it. The lookahead offers a predicate where a condition may start, as an expression of type
`WqlExpressionType.Predicate`; a scalar function is of type `Function` and is offered where a value may
stand. The names are listed by `PredicateNames` and `FunctionNames`.

#### Text predicates and their short form
A word search names the attribute it reads. A search in everything an item holds is a predicate of the
application, since only the application knows where its texts are. It implements
`IWqlTextPredicate<TIndexItem>` with `BindText(arguments)`, or is registered as a
`WqlTextPredicate<TIndexItem>`, and answers its hits: the condition an item with the text meets, and the one
an item meets that holds it at a prominent place, a title say (null where the places do not differ).
`WqlTextHits<TIndexItem>.Of(ids, prominent)` builds both from ids:

```csharp
parser.RegisterPredicate(new WqlTextPredicate<Issue>("fulltext", arguments =>
{
    var hits = Texts.Search((string)arguments[0]);

    return WqlTextHits<Issue>.Of(hits.Ids, hits.InTitle);
}));

parser.TextPredicate = "fulltext";
```

`TextPredicate` names the predicate the text operator calls when no attribute stands before it:
`~ "server"` is then `fulltext("server")`, and joins other conditions like any
(`~ "server" and Priority = "High"`, `not ~ "server"`, `linkedWith(~ "server")`). Both forms are bound by
the same code, so they find the same items and are refused with the same message. The short form takes one
constant and none of the options of a word search (`~80`, `:2`). Any registered predicate may be named; without
a name, or while no predicate of the name is registered, a condition has to name its attribute as before.
`AcceptsTextForm` tells which of both applies. The lookahead reports the operator as
`WqlExpressionType.Predicate`, as it begins a condition and compares nothing. For the statements the index
manager reads, `IndexManager.RegisterWqlTextPredicate<TIndexItem>(name)` names the predicate.

A statement the `IndexManager` reads as text knows the predicates registered with
`IndexManager.RegisterWqlPredicate<TIndexItem>(predicate)`, and `CreateWqlParser<TIndexItem>()` of the
manager returns a parser with them and the registered functions. A REST endpoint of WebApp reads the WQL
of its clients with the parser from `CreateWqlParser()`, which by default is the parser of the index
manager; an endpoint registers predicates of its own in an override of that method.

## Registered attributes
A statement names the properties of the item. A value the application computes for an item, or keeps
apart from it, such as a field stored in rows of its own, is named the same way once it is registered as
an attribute: `IWqlAttribute<TIndexItem>` with `Name`, `Type` and `ToExpression(item)`, which reads the
value, or a `WqlAttribute<TIndexItem, TValue>` built from a selector:

```csharp
parser.RegisterAttribute(new WqlAttribute<Issue, int>("Länge", x => x.Summary.Length));
// Länge > 10 order by Länge desc
```

The name is one word of letters (of any script, unlike `<Name>` of the grammar), digits and underscores
that does not start with a digit; any other name throws. A property takes precedence over an attribute of 
its name, registering a name again replaces the attribute, `RemoveAttribute(name)` removes it, `RegisteredAttributes` 
lists them. An attribute stands wherever a property may stand, every operator applies by its `Type`, and the 
lookahead offers it after the properties, with the values of an enum or `bool` type. No reverse index holds its 
value: the index path tests it item by item.

An attribute whose value no query provider reaches implements `IWqlResolvedAttribute<TIndexItem>`. Each
condition on it is handed to `Resolve(item, condition)` as a lambda over the value (called with null for
an item that holds none), and the attribute answers an expression over the item instead, typically the
`Contains` of the ids whose value meets the condition, computed when the expression is built. The
answer stands in for the condition in memory, in the index path and in a translatable query alike. A
condition that compares the attribute with another attribute or passes it to a function, and an
ordering by it, read the value through `ToExpression` as with any attribute.

A registered attribute whose value is an object a statement reaches into implements
`IWqlPathAttribute<TIndexItem>`: after its name and a dot a statement names a member of that object,
`Manufacturer.Description`. When a name is neither a property nor a registered attribute and begins with
the name of a path attribute and a dot, the parser hands the rest of the path to `Member(path)`, which
answers the attribute of the whole path (its name the path as the members spell it, its type that of the
member) or null for a path that names nothing (reported as `wql.attribute_unknown`). The answer may again
be a path attribute and may resolve its conditions itself, so a path may be of any length
(`Manufacturer.Supplier.Name`). `Members` lists the names a path continues with, which the lookahead of a
prompt offers after the dot. `FindAttribute(name)` answers the registered attribute a name denotes, a path
included.

## Relevance
`order by` sorts by the values of the items. How well an item answers a statement is no value of the item, so
it is judged by a ranking, `IWqlRanking<TIndexItem>`, which the application sets as `Ranking` of a parser or
registers with `IndexManager.RegisterWqlRanking<TIndexItem>(ranking)`. A statement is ranked

- if its order names the ranking: `Title ~ 'server' order by relevance`. The best items stand first;
  `relevance asc` turns the order around. The ranking may stand among attributes
  (`order by State, relevance`).
- if it searches a text and names no order. Only the word search `~` and a text predicate count as such a
  search, also under a negation; `!~`, `=` and `contains` do not, and neither does a search within the argument
  of a predicate, which speaks of other items.

Every other statement is ordered as without a ranking. `IWqlStatement.IsRanked` tells which case applies.

`WqlTextRanking<TIndexItem>` ranks by where the texts stand:

```csharp
indexManager.RegisterWqlRanking(new WqlTextRanking<Issue>
(
    "relevance",
    ["Key", "Title"],
    (x => x.Updated, true),
    (x => x.Id, false)
));
```

Each searched text counts once per item, at its best place: a hit on one of the prominent attributes (or a
prominent hit of a text predicate) weighs more than one anywhere else. Items are sorted by the number of texts at
a prominent place, then by the number of those found elsewhere, so no number of hits in a body outweighs one in a
title. The keys that follow order items of the same rank; the last one should differ for every item, or
the pages of a result may repeat or miss one. A negated condition is no hit.

The rank is built from the conditions of the statement themselves, in the mode of the query. An item is
therefore judged by exactly the hits that selected it: `~` counts whole words where the text matcher or the index
answers and parts of words where a database does, and a condition that finds nothing for a reader gives them no
hint through the order either. The keys are sums of `CASE WHEN`, which a query provider translates, and are part
of the query, so `skip`, `take` and the pages of an endpoint are cut out of the ranked result.

The name of the ranking is reserved in an order only. A property of the item of the same name takes precedence,
a registered attribute does not. Without a ranking the word is an unknown attribute.

## Former values
The index holds the values of the present. A statement asks for those of the past once a history provider
is registered:

```wql
Assignee was 'Max'
Assignee was in ('Max', 'Erika') during ('2026-01-01', '2026-03-31')
State changed after '2026-01-01' by 'Erika'
```

|Condition                 |Finds the items
|--------------------------|----------------------------------------------------------------
|`X was v`                 |that hold or held the value at some time; `null` asks for no value
|`X was not v`             |that never held it
|`X was in (a, b)`         |that held one of the values
|`X was not in (a, b)`     |that never held any of them
|`X changed`               |whose value was changed

Qualifiers follow the condition in any order, each kind once:

|Qualifier         |Narrows to
|------------------|----------------------------------------------------------------
|`after d`         |the time later than the moment
|`before d`        |the time earlier than the moment
|`during (a, b)`   |the time from the first to the second moment, both included; a second date without a time (or `day()`) counts its whole day, a written midnight is a moment
|`by n`            |the changes this author made

A value is held from the change that set it to the next one, so `was` with a period finds the items that held 
the value within the period, not only those it was set in. Values compare as with `=`. `was not` is the 
negation of the whole condition, qualifiers included. A period that ends before it begins is a statement error. A date is taken as written; the moments a provider 
receives are UTC.

The application answers these conditions with an `IWqlHistoryProvider<TIndexItem>`: `Supports(attribute)` tells 
whether the history of an attribute is recorded, `Find(query)` returns the ids of the items a `WqlHistoryQuery` 
holds for (`Attribute`, `Type`, `Matches`, `From`, `Until`, `IsAuthor`; `Overlaps(start, end)` judges the time a 
value was held, `Contains(moment)` the time of a change). `Matches` is null for `changed`; a negation is turned 
around by the statement and never reaches the provider. The provider is registered with 
`IndexManager.RegisterWqlHistory<TIndexItem>(provider)` for the statements the manager reads, or set as 
`HistoryProvider` of a parser. Without one, and for an attribute it does not support, the condition is a 
statement error.

Like a predicate, the condition is bound to a set of ids when the statement is parsed: it runs in memory, in the 
index path and in a translatable query alike, and a statement holding one is not to be cached. The conditions 
implement `IWqlHistoryCondition<TIndexItem>`.

```wql
Manufacturer.Description ~ 'printer'
Manufacturer.Supplier.Name = 'ACME' order by Manufacturer.Name
```

Attributes that every statement over an item type should know are registered with the index manager as a
source, `IndexManager.RegisterWqlAttributes<TIndexItem>(source)`, a function answering the attributes of
the moment; it is asked for every parser `CreateWqlParser<TIndexItem>()` creates, and an attribute it
answers under a name no statement can write is left out. `RemoveWqlAttributes<TIndexItem>(source)` removes
the source.
