using System.Windows.Media;

namespace BitchManager.UI;

/// <summary>Maps the Mac app's SF Symbol names to Segoe Fluent Icons / Segoe MDL2 Assets glyphs.</summary>
public static class Icons
{
    public static readonly FontFamily Font = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    private static readonly Dictionary<string, string> Exact = new()
    {
        ["antenna.radiowaves.left.and.right"] = "\uE704", ["dot.radiowaves.left.and.right"] = "\uE704", ["wave.3.right"] = "\uE701",
        ["wave.3.forward.circle.fill"] = "\uE701", ["network"] = "\uE968", ["safari"] = "\uE909",
        ["apple.terminal.fill"] = "\uE756", ["applescript"] = "\uE756", ["command"] = "\uE765", ["command.square.fill"] = "\uE765",
        ["arrow.clockwise"] = "\uE72C", ["arrow.counterclockwise"] = "\uE7A7", ["arrow.counterclockwise.circle.fill"] = "\uE7A7",
        ["arrow.down.circle.fill"] = "\uE896", ["arrow.down.doc.fill"] = "\uE896", ["arrow.up.doc.fill"] = "\uE898",
        ["arrow.down.to.line"] = "\uE896", ["arrow.up.to.line"] = "\uE898", ["arrow.down.left.square.fill"] = "\uE73F",
        ["arrow.down.right.and.arrow.up.left"] = "\uE73F", ["arrow.up.left.and.arrow.down.right"] = "\uE740",
        ["arrow.down.and.line.horizontal.and.arrow.up"] = "\uE8CB", ["arrow.left.and.right"] = "\uE8AB", ["arrow.up.and.down"] = "\uE8CB",
        ["arrow.triangle.2.circlepath"] = "\uE895", ["arrow.uturn.backward"] = "\uE7A7", ["arrow.uturn.backward.circle.fill"] = "\uE7A7",
        ["arrow.uturn.forward"] = "\uE7A6", ["arrow.uturn.forward.circle.fill"] = "\uE7A6",
        ["bolt.fill"] = "\uE945", ["bolt.horizontal.fill"] = "\uE945", ["cable.connector"] = "\uE703", ["cable.connector.slash"] = "\uE8CD",
        ["chart.bar.xaxis"] = "\uE9D2", ["checkmark"] = "\uE73E", ["checkmark.circle.fill"] = "\uE930", ["checkmark.seal.fill"] = "\uE930",
        ["chevron.down"] = "\uE70D", ["chevron.up"] = "\uE70E", ["chevron.left"] = "\uE76B", ["chevron.right"] = "\uE76C",
        ["chevron.up.chevron.down"] = "\uE8CB", ["circle.dotted"] = "\uEA3A", ["circle"] = "\uEA3A", ["circle.grid.3x3.fill"] = "\uF0E2",
        ["circle.hexagonpath"] = "\uE9F5", ["cloud.bolt.rain.fill"] = "\uE753", ["cloud.rain.fill"] = "\uE753", ["cpu"] = "\uE950",
        ["cpu.fill"] = "\uE950", ["dial.low.fill"] = "\uE9E9", ["dial.medium.fill"] = "\uE9E9", ["doc.badge.arrow.up"] = "\uE77F",
        ["doc.badge.arrow.up.fill"] = "\uE77F", ["doc.on.doc"] = "\uE8C8", ["doc.on.doc.fill"] = "\uE8C8",
        ["exclamationmark.octagon.fill"] = "\uEA39", ["exclamationmark.triangle.fill"] = "\uE7BA", ["externaldrive.fill.badge.checkmark"] = "\uE74E",
        ["film.fill"] = "\uE8B2", ["film.stack"] = "\uE8B2", ["flame.fill"] = "\uE9CA", ["folder.fill.badge.plus"] = "\uE8F4",
        ["gearshape.fill"] = "\uE713", ["gearshape"] = "\uE713", ["graduationcap.fill"] = "\uE7BE", ["hand.draw.fill"] = "\uEDC6",
        ["hand.tap.fill"] = "\uE815", ["hand.wave.fill"] = "\uE815", ["hand.point.down.fill"] = "\uE74B", ["hand.point.up.left.fill"] = "\uE74A",
        ["heart.fill"] = "\uEB52", ["keyboard"] = "\uE765", ["keyboard.fill"] = "\uE765", ["lightbulb"] = "\uEA80", ["lightbulb.fill"] = "\uEA80",
        ["line.3.horizontal"] = "\uE700", ["list.bullet"] = "\uE8FD", ["macwindow"] = "\uE737", ["macwindow.badge.plus"] = "\uE8A7",
        ["macwindow.on.rectangle"] = "\uE8A7", ["magnifyingglass"] = "\uE721", ["memorychip.fill"] = "\uE964",
        ["minus.circle"] = "\uE738", ["minus.circle.fill"] = "\uE738", ["minus.magnifyingglass"] = "\uE71F", ["plus.magnifyingglass"] = "\uE8A3",
        ["moon.fill"] = "\uE708", ["music.mic"] = "\uE720", ["music.note.list"] = "\uE90B", ["paintbrush.fill"] = "\uE771",
        ["paintbrush.pointed.fill"] = "\uE771", ["paintpalette"] = "\uE790", ["paintpalette.fill"] = "\uE790", ["paperplane.fill"] = "\uE724",
        ["pencil"] = "\uE70F", ["photo.badge.checkmark"] = "\uEB9F", ["pianokeys"] = "\uE8D6", ["pianokeys.fill"] = "\uE8D6",
        ["play.circle.fill"] = "\uE768", ["play.fill"] = "\uE768", ["playpause.fill"] = "\uE768", ["plus.circle.dashed"] = "\uE710",
        ["plus.circle.fill"] = "\uE710", ["plus.square.on.square.fill"] = "\uE8C8", ["point.3.connected.trianglepath.dotted"] = "\uE968",
        ["point.3.filled.connected.trianglepath.dotted"] = "\uE968", ["poweroff"] = "\uE7E8", ["rectangle.bottomthird.inset.filled"] = "\uE90E",
        ["rectangle.split.3x1.fill"] = "\uE8A9", ["shippingbox.fill"] = "\uE7B8", ["sidebar.left"] = "\uE90C", ["sidebar.right"] = "\uE90D",
        ["slider.horizontal.2.square"] = "\uE9E9", ["slider.horizontal.2.square.on.square"] = "\uE9E9", ["slider.horizontal.3"] = "\uE9E9",
        ["slider.horizontal.below.rectangle"] = "\uE9E9", ["slider.vertical.3"] = "\uE9E9", ["sparkles"] = "\uE945",
        ["speaker.slash.fill"] = "\uE74F", ["speaker.wave.2.fill"] = "\uE767", ["speaker.wave.3.fill"] = "\uE767",
        ["square.grid.2x2.fill"] = "\uF0E2", ["square.grid.3x3.fill"] = "\uF0E2", ["square.grid.4x3.fill"] = "\uF0E2",
        ["square.split.bottomrightquarter"] = "\uE8A9", ["stop.fill"] = "\uE71A", ["sun.max.fill"] = "\uE706", ["switch.2"] = "\uE8AB",
        ["textformat.size"] = "\uE8E9", ["textformat.size.larger"] = "\uE8E8", ["textformat.size.smaller"] = "\uE8E7",
        ["theatermasks.fill"] = "\uE7FC", ["trash"] = "\uE74D", ["trash.fill"] = "\uE74D", ["trash.circle.fill"] = "\uE74D",
        ["tv.fill"] = "\uE7F4", ["video.fill"] = "\uE714", ["wand.and.stars"] = "\uE945", ["waveform.badge.plus"] = "\uE8D6",
        ["waveform.circle.fill"] = "\uE8D6", ["waveform.path"] = "\uE8D6", ["waveform.path.ecg"] = "\uE9D9", ["waveform"] = "\uE8D6",
        ["xmark"] = "\uE711", ["xmark.circle"] = "\uE711", ["xmark.circle.fill"] = "\uE711", ["xmark.octagon.fill"] = "\uEA39",
        ["flag.checkered"] = "\uE7C1", ["info.circle"] = "\uE946", ["info.circle.fill"] = "\uE946", ["questionmark.circle"] = "\uE897",
        ["pin.fill"] = "\uE718", ["pin"] = "\uE718", ["pin.slash"] = "\uE77A", ["eye"] = "\uE7B3", ["eye.slash"] = "\uED1A",
        ["star.fill"] = "\uE735", ["star"] = "\uE734", ["bell.fill"] = "\uEA8F", ["lock.fill"] = "\uE72E", ["plus"] = "\uE710", ["minus"] = "\uE738",
        ["square.and.arrow.down"] = "\uE896", ["square.and.arrow.up"] = "\uE898", ["arrow.down.circle"] = "\uE896", ["timer"] = "\uE916",
        ["metronome.fill"] = "\uE916", ["clock.fill"] = "\uE916", ["music.note"] = "\uEC4F", ["record.circle"] = "\uE7C8",
        ["plus.circle"] = "\uE710",
        ["scope"] = "\uE7C8", ["paintbrush"] = "\uE771", ["bolt.circle.fill"] = "\uE945",
        ["checkmark.square.fill"] = "\uE73D", ["square"] = "\uE739", ["app.badge.fill"] = "\uECAA", ["textformat"] = "\uE8D2",
        ["person.crop.square.fill"] = "\uE77B", ["folder.badge.plus"] = "\uE8F4",
    };

    private static readonly (string key, string glyph)[] Fuzzy =
    {
        ("gear", "\uE713"), ("trash", "\uE74D"), ("play", "\uE768"), ("stop", "\uE71A"), ("pause", "\uE769"), ("bolt", "\uE945"),
        ("sparkle", "\uE945"), ("wand", "\uE945"), ("speaker", "\uE767"), ("wave", "\uE8D6"), ("music", "\uEC4F"), ("piano", "\uE8D6"),
        ("keyboard", "\uE765"), ("slider", "\uE9E9"), ("dial", "\uE9E9"), ("light", "\uEA80"), ("sun", "\uE706"), ("moon", "\uE708"),
        ("flame", "\uE9CA"), ("heart", "\uEB52"), ("grid", "\uF0E2"), ("square", "\uE739"), ("circle", "\uEA3A"), ("arrow", "\uE72A"),
        ("doc", "\uE8A5"), ("folder", "\uE8B7"), ("paint", "\uE790"), ("brush", "\uE771"), ("film", "\uE8B2"), ("tv", "\uE7F4"),
        ("video", "\uE714"), ("radio", "\uE704"), ("antenna", "\uE704"), ("network", "\uE968"), ("cable", "\uE703"), ("hand", "\uE815"),
        ("checkmark", "\uE73E"), ("xmark", "\uE711"), ("exclamation", "\uE7BA"), ("chevron", "\uE76C"), ("cloud", "\uE753"),
        ("star", "\uE735"), ("person", "\uE77B"), ("terminal", "\uE756"), ("cpu", "\uE950"), ("memory", "\uE964"), ("window", "\uE737"),
        ("theater", "\uE7FC"), ("mic", "\uE720"), ("drop", "\uEB42"), ("snow", "\uE9C8"), ("leaf", "\uE9CA"), ("hare", "\uE945"),
        ("tortoise", "\uE916"), ("eye", "\uE7B3"), ("flag", "\uE7C1"), ("house", "\uE80F"), ("bell", "\uEA8F"), ("tag", "\uE8EC"),
    };

    public static string Glyph(string sfName)
    {
        if (string.IsNullOrEmpty(sfName)) return "\uE734";
        if (Exact.TryGetValue(sfName, out var g)) return g;
        foreach (var (key, glyph) in Fuzzy)
            if (sfName.Contains(key, StringComparison.Ordinal)) return glyph;
        return "\uE734";
    }
}
