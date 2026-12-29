global using NStar.Core;
global using NStar.Dictionaries;
global using NStar.ExtLinq;
global using NStar.MathLib;
global using System;
global using System.Diagnostics;
global using G = System.Collections.Generic;
global using String = NStar.Core.String;

namespace PL051.NStar;

[DebuggerDisplay("{ToString()}")]
public sealed class TreeBranch
{
	public static int LastTreePos { get; private set; }
	public String Name { get; set; }
	public int Pos { get => LastTreePos = field; set; }
	public int EndPos { get; set; }
	public List<TreeBranch> Elements { get; set; }
	public BlockStack Container { get; set; }
	public object? Extra { get; set; }
	public TreeBranch? Parent { get; private set; }

	public TreeBranch this[Index index]
	{
		get => Elements[index];
		set
		{
			Elements[index] = value;
			value.Parent = this;
			EndPos = Length == 0 ? Pos + 1 : Elements[^1].EndPos;
		}
	}

	public int Length => Elements.Length;
	public int FullCount => Elements.Length + Elements.Sum(x => x.FullCount);
	public int FirstPos => Length == 0 ? Pos : Elements[0].Pos;

	public TreeBranch(string name, int pos, BlockStack container)
		: this(String.ReturnOrConstruct(name), pos, container) { }

	public TreeBranch(string name, int pos, int endPos, BlockStack container)
		: this(String.ReturnOrConstruct(name), pos, endPos, container) { }

	public TreeBranch(string name, TreeBranch element, BlockStack? container = null)
		: this(String.ReturnOrConstruct(name), element, container) { }

	public TreeBranch(string name, List<TreeBranch> elements, BlockStack? container = null)
		: this(String.ReturnOrConstruct(name), elements, container) { }

	public TreeBranch(String name, int pos, BlockStack container)
	{
		Name = name;
		Pos = pos;
		EndPos = pos + 1;
		Elements = [];
		Container = container;
	}

	public TreeBranch(String name, int pos, int endPos, BlockStack container)
	{
		Name = name;
		Pos = pos;
		EndPos = endPos;
		Elements = [];
		Container = container;
	}

	public TreeBranch(String name, TreeBranch element, BlockStack? container = null)
	{
		Name = name;
		Pos = element.Pos;
		EndPos = element.EndPos;
		Elements = [element];
		element.Parent = this;
		Container = container ?? element.Container;
	}

	public TreeBranch(String name, List<TreeBranch> elements, BlockStack? container = null)
	{
		Name = name;
		Pos = elements.Length == 0 ? throw new ArgumentException(null, nameof(elements)) : elements[0].Pos;
		EndPos = elements.Length == 0 ? throw new ArgumentException(null, nameof(elements)) : elements[^1].EndPos;
		Elements = elements;
		Elements.ForEach(x => x.Parent = this);
		Container = container ?? elements[0].Container;
	}

	public TreeBranch(TreeBranch other)
	{
		Name = other.Name;
		Pos = other.Pos;
		EndPos = other.EndPos;
		Elements = other.Elements;
		Elements.ForEach(x => x.Parent = this);
		Container = other.Container;
		Extra = other.Extra;
	}

	public static TreeBranch DoNotAdd() => new(nameof(DoNotAdd), 0, int.MaxValue, new());

	public void Add(TreeBranch item)
	{
		if (item is TreeBranch branch && !branch.Equals(DoNotAdd()))
		{
			Elements.Add(item);
			item.Parent = this;
			EndPos = item.EndPos;
		}
	}

	public void AddRange(G.IEnumerable<TreeBranch> collection)
	{
		Elements.AddRange(collection);
		foreach (var x in collection)
			x.Parent = this;
		EndPos = Length == 0 ? Pos + 1 : Elements[^1].EndPos;
	}

	public List<TreeBranch> GetRange(int index, int count) => Elements.GetRange(index, count);

	public void Insert(int index, TreeBranch item)
	{
		Elements.Insert(index, item);
		item.Parent = this;
		EndPos = Length == 0 ? Pos + 1 : Elements[^1].EndPos;
	}

	public void Insert(TreeBranch item) => Insert(0, item);

	public void Insert(int index, G.IEnumerable<TreeBranch> collection)
	{
		Elements.Insert(index, collection);
		foreach (var x in collection)
			x.Parent = this;
		EndPos = Length == 0 ? Pos + 1 : Elements[^1].EndPos;
	}

	public void Insert(G.IEnumerable<TreeBranch> collection) => Insert(0, collection);

	public bool IsAncestorOf(TreeBranch descendant)
	{
		var branch = descendant;
		while (branch is not null)
		{
			if (Equals(branch))
				return true;
			branch = branch.Parent;
		}
		return false;
	}

	public void Remove(int index, int count)
	{
		Elements.Remove(index, count);
		EndPos = Length == 0 ? Pos + 1 : Elements[^1].EndPos;
	}

	public void RemoveEnd(int index)
	{
		Elements.RemoveEnd(index);
		EndPos = Length == 0 ? Pos + 1 : Elements[^1].EndPos;
	}

	public void RemoveAt(int index)
	{
		Elements.RemoveAt(index);
		EndPos = Length == 0 ? Pos + 1 : Elements[^1].EndPos;
	}

	public void Replace(TreeBranch branch)
	{
		Name = branch.Name;
		Pos = branch.Pos;
		EndPos = branch.EndPos;
		Elements = branch.Elements;
		Elements.ForEach(x => x.Parent = this);
		Container = branch.Container;
		Extra = branch.Extra;
	}

	public override bool Equals(object? obj) => obj is TreeBranch m && (ReferenceEquals(this, m) || Name == m.Name
		&& (Extra?.Equals(m.Extra) ?? m.Extra is null) && RedStarSoftLinq.Equals(Elements, m.Elements, (x, y) => x.Equals(y)));

	public override int GetHashCode() => Name.GetHashCode() ^ Elements.GetHashCode() ^ (Extra?.GetHashCode() ?? 77777777);

	public string ToShortString()
	{
		if (Length != 0)
			return "(" + string.Join(", ", Elements.ToArray(x => x.ToShortString()))
				+ (Extra is null ? "" : " : " + Extra.ToString()) + ")";
		else if (Extra is null)
			return Name.ToString();
		else if (Name == "type" && Extra is NStarType NStarType)
			return NStarType.ToString();
		else
			return "(" + Name + " :: " + Extra.ToString() + ")";
	}

	public override string ToString() => ToString(new());

	private string ToString(BlockStack container)
	{
		string? infoString;
		if (RedStarSoftLinq.Equals(container, Container))
			infoString = Name.ToString();
		else if (Container.StartsWith(container))
			infoString = Name + ("@" + string.Join(".", Container.Skip(container.Length).ToArray(x => x.ToString())));
		else
			infoString = Name + ("@" + string.Join(".", Container.ToArray(x => x.ToString())));
		if (Length == 0)
			return (Extra is null ? infoString : "(" + infoString + " :: " + Extra.ToString() + ")") + "#" + Pos.ToString();
		return "(" + infoString + " : " + string.Join(", ", Elements.ToArray(x => x.ToString(Container)))
			+ (Extra is null ? "" : " : " + Extra.ToString()) + ")";
	}
}
