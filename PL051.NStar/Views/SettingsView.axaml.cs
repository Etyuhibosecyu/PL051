using Avalonia.Controls;
using Avalonia.Interactivity;

namespace PL051.NStar.Views;

public partial class SettingsView : UserControl
{
	public SettingsView() => InitializeComponent();

	private void ComboCharactersInLine_SelectionChanged(object? sender, SelectionChangedEventArgs e)
	{
		if (ComboCharactersInLine is null)
			return;
		CodeStyleRules.CharactersInLineStrictness = (RuleStrictness)ComboCharactersInLine.SelectedIndex;
	}

	private void ComboLinesInFunction_SelectionChanged(object? sender, SelectionChangedEventArgs e)
	{
		if (ComboLinesInFunction is null)
			return;
		CodeStyleRules.LinesInFunctionStrictness = (RuleStrictness)ComboLinesInFunction.SelectedIndex;
	}

	private void ComboFunctionsInClass_SelectionChanged(object? sender, SelectionChangedEventArgs e)
	{
		if (ComboFunctionsInClass is null)
			return;
		CodeStyleRules.FunctionsInClassStrictness = (RuleStrictness)ComboFunctionsInClass.SelectedIndex;
	}

	private void CheckBoxMinimumFiles_CheckedChanged(object? sender, RoutedEventArgs e)
	{
		if (CheckBoxMinimumFiles is null)
			return;
		CodeStyleRules.MinimumFiles = CheckBoxMinimumFiles.IsChecked ?? false;
	}

	private void CheckBoxTestEnvironment_CheckedChanged(object? sender, RoutedEventArgs e)
	{
		if (CheckBoxTestEnvironment is null)
			return;
		CodeStyleRules.TestEnvironment = CheckBoxTestEnvironment.IsChecked ?? false;
	}

	private void CheckBoxZeroBasedIndexes_CheckedChanged(object? sender, RoutedEventArgs e)
	{
		if (CheckBoxZeroBasedIndexes is null)
			return;
		CodeStyleRules.ZeroBasedIndexes = CheckBoxZeroBasedIndexes.IsChecked ?? false;
	}

	private void Close_Click(object? sender, RoutedEventArgs e) => IsVisible = false;
}
