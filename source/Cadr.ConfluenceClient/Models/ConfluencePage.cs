using Newtonsoft.Json;
using System.Collections.Generic;

namespace DecEA.ConfluencePublisher.Models;

public class ConfluencePage
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("type")]
    public string Type { get; set; } = string.Empty;

    [JsonProperty("title")]
    public string Title { get; set; } = string.Empty;

    [JsonProperty("space")]
    public ConfluenceSpace? Space { get; set; }

    [JsonProperty("version")]
    public ConfluenceVersion? Version { get; set; }

    [JsonProperty("body")]
    public ConfluenceBody? Body { get; set; }

    [JsonProperty("metadata")]
    public ConfluenceMetadata? Metadata { get; set; }

    [JsonProperty("_links")]
    public ConfluenceLinks? Links { get; set; }

    [JsonProperty("ancestors")]
    public List<ConfluencePage>? Ancestors { get; set; }
}

public class ConfluenceSpace
{
    [JsonProperty("id")]
    public int Id { get; set; }

    [JsonProperty("key")]
    public string Key { get; set; } = string.Empty;

    [JsonProperty("name")]
    public string Name { get; set; } = string.Empty;

    [JsonProperty("type")]
    public string Type { get; set; } = string.Empty;
}

public class ConfluenceSpaceList
{
    [JsonProperty("results")]
    public List<ConfluenceSpace> Results { get; set; } = new List<ConfluenceSpace>();

    [JsonProperty("start")]
    public int Start { get; set; }

    [JsonProperty("limit")]
    public int Limit { get; set; }

    [JsonProperty("size")]
    public int Size { get; set; }

    [JsonProperty("_links")]
    public ConfluencePageListLinks? Links { get; set; }
}

public class ConfluenceVersion
{
    [JsonProperty("number")]
    public int Number { get; set; }
}

public class ConfluenceBody
{
    [JsonProperty("storage")]
    public ConfluenceBodyContent? Storage { get; set; }

    [JsonProperty("view")]
    public ConfluenceBodyContent? View { get; set; }

    [JsonProperty("wiki")]
    public ConfluenceBodyContent? Wiki { get; set; }
}

public class ConfluenceBodyContent
{
    [JsonProperty("value")]
    public string Value { get; set; } = string.Empty;

    [JsonProperty("representation")]
    public string Representation { get; set; } = string.Empty;
}

public class ConfluenceMetadata
{
    [JsonProperty("labels")]
    public ConfluenceLabels? Labels { get; set; }
}

public class ConfluenceLabels
{
    [JsonProperty("results")]
    public List<ConfluenceLabel> Results { get; set; } = new List<ConfluenceLabel>();
}

public class ConfluenceLabel
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("name")]
    public string Name { get; set; } = string.Empty;
}

public class ConfluenceLinks
{
    [JsonProperty("webui")]
    public string? WebUi { get; set; }

    [JsonProperty("self")]
    public string? Self { get; set; }
}

public class ConfluencePageList
{
    [JsonProperty("results")]
    public List<ConfluencePage> Results { get; set; } = new List<ConfluencePage>();

    [JsonProperty("start")]
    public int Start { get; set; }

    [JsonProperty("limit")]
    public int Limit { get; set; }

    [JsonProperty("size")]
    public int Size { get; set; }

    [JsonProperty("_links")]
    public ConfluencePageListLinks? Links { get; set; }
}

public class ConfluencePageListLinks
{
    [JsonProperty("next")]
    public string? Next { get; set; }

    [JsonProperty("prev")]
    public string? Prev { get; set; }
}

public class ConfluenceChildren
{
    [JsonProperty("page")]
    public ConfluencePageList? Page { get; set; }
}