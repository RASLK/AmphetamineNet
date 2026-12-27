#import "../Native/mac_status_item.m"
#include <stdio.h>
#include <stdlib.h>

// Supply an offscreen button without registering a status item with AppKit.
@interface TestStatusItem : NSStatusItem
@property(nonatomic, strong) NSStatusBarButton *fixtureButton;
@end

@implementation TestStatusItem
- (NSStatusBarButton *)button
{
    return self.fixtureButton;
}
@end

static void Require(BOOL condition, NSString *timer, const char *reason)
{
    if (!condition) {
        fprintf(stderr, "FAIL timer '%s': %s\n", timer.UTF8String, reason);
        exit(EXIT_FAILURE);
    }
}

static NSRect SetTimer(AmphetamineStatusItem *host, NSString *timer, BOOL showTimer)
{
    NSStatusBarButton *button = host.item.button;
    amphetamine_status_item_set_text((__bridge void *)host, NULL, timer.UTF8String, showTimer, 0);
    Require(host.item.length == 80, timer, "the menu item changed width");
    Require([button.title isEqualToString:timer], timer, "unexpected text beside icon");
    NSRect bounds = NSMakeRect(0, 0, host.item.length, 24);
    NSRect image = [button.cell imageRectForBounds:bounds];
    Require(NSWidth(image) == (timer.length ? 30 : 72), timer, "image was scaled");
    if (timer.length == 0) {
        Require(button.imagePosition == NSImageOnly && fabs(NSMidX(image) - NSMidX(bounds)) <= .5, timer,
                "the sole icon is not centred");
        return image;
    }
    NSAttributedString *title = button.attributedTitle;
    NSFont *font = [title attribute:NSFontAttributeName atIndex:0 effectiveRange:NULL];
    Require(fabs(title.size.width - 37.75) < .1, timer, "the digit area moved");
    Require(font.pointSize >= (timer.length <= 5 ? 12.5 : 8), timer, "digits too small");
    for (NSUInteger i = 0; i + 1 < timer.length; ++i) {
        Require(![title attribute:NSKernAttributeName atIndex:i effectiveRange:NULL], timer,
                "do not stretch digits to fill the slot");
    }
    NSRect text = [button.cell titleRectForBounds:bounds];
    Require(button.imagePosition == NSImageLeft && NSMinX(text) > NSMaxX(image) && NSWidth(text) >= 37.5 &&
                NSMaxX(text) <= NSWidth(bounds),
            timer, "countdown clipped or inside artwork");
    return text;
}

static void ShowFixture(AmphetamineStatusItem *host, State state, Theme theme, int flags, int hover, int scene)
{
    amphetamine_status_item_show_fold((__bridge void *)host, state, theme, flags, 12, scene < 0, hover, MAX(0, scene), -1, -1, 0);
}

static int EarlyClicks;
static int QuickClicks;
static BOOL AcceptQuickClick;
static int AppearanceEvents;
static void CountAppearance(__unused int32_t reduced)
{
    AppearanceEvents++;
}
static void EarlyClick(int32_t x, int32_t y, int32_t width, int32_t height)
{
    Require(x == 0 && y == 0 && width == 0 && height == 0, @"", "unlaid-out click returned a concrete anchor");
    EarlyClicks++;
}

static int32_t QuickClick(void)
{
    QuickClicks++;
    return AcceptQuickClick;
}

static NSEvent *ClickEvent(NSEventType type, NSEventModifierFlags modifiers)
{
    NSRect frame = NSScreen.screens.firstObject.frame;
    NSPoint middle = NSMakePoint(NSMidX(frame), NSMidY(frame));
    return [NSEvent mouseEventWithType:type location:middle modifierFlags:modifiers timestamp:0
                        windowNumber:0 context:nil eventNumber:0 clickCount:1 pressure:0];
}

static int AnchoredClicks;
static void AnchoredClick(int32_t x, int32_t y, int32_t width, int32_t height)
{
    Require(x == 114 && y == 0 && width == 1 && height > 0, @"", "early click lost its global coordinates");
    AnchoredClicks++;
}

static void VerifyAnchors(AmphetamineStatusItem *host)
{
    NSRect primary = NSMakeRect(0, 0, 1512, 1180);
    Require(!IsMenuBarRect(NSMakeRect(8, 0, 98, 22), primary, 24), @"", "startup window was accepted as tray");
    Require(IsMenuBarRect(NSMakeRect(1241, 1148, 98, 25), primary, 24), @"", "settled tray window was rejected");
    NSRect secondary = NSMakeRect(-1920, 180, 1920, 1080);
    NSRect feedback = ShortcutFeedbackFrame(NSMakeRect(-88, 1229, 80, 25), secondary, 240, 32);
    Require(NSContainsRect(secondary, feedback) && NSMaxY(feedback) == 1223, @"", "feedback left the active screen");
    amphetamine_status_item_shortcut_feedback((__bridge void *)host, "Manual session started", 1);
    Require(host.feedback == nil, @"", "offscreen shortcut feedback appeared before layout");
    Require(IsMenuBarRect(NSMakeRect(-151, 1229, 98, 25), secondary, 24), @"", "offset monitor tray was rejected");
    Require(!IsMenuBarRect(NSMakeRect(-151, 1229, 98, 25), primary, 24), @"", "wrong monitor was accepted");
    int32_t x, y, width, height;
    NSRect click = MenuBarClickRect(NSMakePoint(-100.4, 1244), secondary, 26);
    WriteMenuAnchor(click, NSMaxY(primary), &x, &y, &width, &height);
    Require(x == -101 && y == -80 && width == 1 && height == 26, @"", "lost early click on secondary screen");
    Require(NSIsEmptyRect(MenuBarClickRect(NSMakePoint(-100, 1244), primary, 24)), @"", "click switched screens");
    Require(NSIsEmptyRect(MenuBarClickRect(NSZeroPoint, primary, 24)), @"", "initial window origin became an anchor");
    Require(NSIsEmptyRect(MenuBarClickRect(NSMakePoint(580, 520), primary, 24)), @"", "desktop became a menu anchor");
    Require(NSIsEmptyRect(MenuBarClickRect(NSMakePoint(NAN, 1160), primary, 24)), @"", "invalid point accepted");
    Require(!ReadButtonBounds(host.item.button, &x, &y, &width, &height), @"",
            "offscreen button returned an anchor");
    // Feed the event directly to the offscreen fixture. Never post a system click.
    host.click = AnchoredClick;
    CGEventRef clickEvent = CGEventCreateMouseEvent(NULL, kCGEventLeftMouseUp, CGPointMake(114, 10), kCGMouseButtonLeft);
    Require(clickEvent != NULL, @"", "failed to create early click");
    [host pressed:host.item.button event:[NSEvent eventWithCGEvent:clickEvent]];
    CFRelease(clickEvent);
    Require(AnchoredClicks == 1, @"", "early mouse click was dropped");
    host.click = EarlyClick;
    [host pressed:host.item.button];
    Require(EarlyClicks == 1, @"", "early click was dropped");
}

static void VerifyQuickClicks(AmphetamineStatusItem *host)
{
    NSStatusBarButton *button = host.item.button;
    NSEvent *right = ClickEvent(NSEventTypeRightMouseUp, 0);
    [host pressed:button event:right];
    Require(EarlyClicks == 2, @"", "unconfigured right click did not fall back");

    host.quickClick = QuickClick;
    [host pressed:button event:right];
    Require(QuickClicks == 1 && EarlyClicks == 3, @"", "declined quick click did not fall back");

    AcceptQuickClick = YES;
    [host pressed:button event:right];
    [host pressed:button event:ClickEvent(NSEventTypeLeftMouseUp, NSEventModifierFlagOption)];
    [host pressed:button event:ClickEvent(NSEventTypeLeftMouseUp, NSEventModifierFlagControl)];
    Require(QuickClicks == 4 && EarlyClicks == 3, @"", "quick click was lost or toggled the flyout");

    [host pressed:button event:ClickEvent(NSEventTypeLeftMouseUp, 0)];
    [host pressed:button event:ClickEvent(NSEventTypeLeftMouseUp, NSEventModifierFlagShift)];
    [host pressed:button event:nil];
    Require(QuickClicks == 4 && EarlyClicks == 6, @"", "ordinary or keyboard click became a quick click");
    [host pressed:button event:ClickEvent(NSEventTypeLeftMouseDown, NSEventModifierFlagOption)];
    Require(QuickClicks == 5 && EarlyClicks == 6, @"", "Option on the originating event was lost");
}

// Exercise the real cell's tracking loop without registering an item, displaying a
// window, or sending input to the user's desktop. The release goes only to NSApp.
static void VerifyTrackedClicks(void)
{
    [NSApplication sharedApplication];
    NSRect frame = NSMakeRect(0, 0, StatusItemWidth, 24);
    NSWindow *window = [[NSWindow alloc] initWithContentRect:frame styleMask:NSWindowStyleMaskBorderless
                                                    backing:NSBackingStoreBuffered defer:NO];
    NSStatusBarButton *button = [[NSStatusBarButton alloc] initWithFrame:frame];
    [window.contentView addSubview:button];
    AmphetamineStatusItem *host = [AmphetamineStatusItem new];
    host.quickClick = QuickClick;
    AcceptQuickClick = YES;
    [host configureClicks:button];

    NSEvent *(^event)(NSEventType, NSEventModifierFlags) = ^(NSEventType type, NSEventModifierFlags flags) {
        return [NSEvent mouseEventWithType:type location:NSMakePoint(NSMidX(frame), NSMidY(frame))
                             modifierFlags:flags timestamp:NSProcessInfo.processInfo.systemUptime
                              windowNumber:window.windowNumber context:nil eventNumber:1 clickCount:1 pressure:1];
    };
    void (^click)(NSEventModifierFlags, NSEventModifierFlags) = ^(NSEventModifierFlags down, NSEventModifierFlags up) {
        NSEvent *press = event(NSEventTypeLeftMouseDown, down);
        [NSApp postEvent:event(NSEventTypeLeftMouseUp, up) atStart:YES];
        [button mouseDown:press];
    };
    int before = QuickClicks;
    click(NSEventModifierFlagOption, 0);
    Require(QuickClicks == before + 1, @"", "Option released before the mouse button was lost");
    [host pressed:button event:nil];
    click(0, 0);
    Require(QuickClicks == before + 1, @"", "previous Option leaked into the next click");
    click(NSEventModifierFlagOption, NSEventModifierFlagOption);
    Require(QuickClicks == before + 2, @"", "held Option did not trigger exactly once");
    click(0, NSEventModifierFlagOption);
    Require(QuickClicks == before + 3, @"", "Option pressed during click was lost");
    click(NSEventModifierFlagControl, 0);
    Require(QuickClicks == before + 4, @"", "Control released before the mouse button was lost");
}

static void VerifyFoldPixels(void)
{
    Look look = {
        .state = Endless, .theme = Glass, .dark = YES, .wide = YES, .lid = 1, .phase = .31, .hover = .3, .fraction = 1};
    NSImage *glass = RenderFoldArtwork(look);
    look.opaqueGlass = YES;
    NSImage *plain = RenderFoldArtwork(look);
    NSBitmapImageRep *shadedBitmap = (NSBitmapImageRep *)glass.representations.firstObject;
    NSBitmapImageRep *solidBitmap = (NSBitmapImageRep *)plain.representations.firstObject;
    Require(shadedBitmap.pixelsWide == 144 && shadedBitmap.pixelsHigh == 40, @"", "expected a 2× raster");
    CGFloat lensAlpha = [shadedBitmap colorAtX:52 y:25].alphaComponent;
    Require(lensAlpha > .26 && lensAlpha < .98, @"", "the lid needs visible translucent artwork");
    Require([solidBitmap colorAtX:52 y:25].alphaComponent > .99, @"", "solid fallback lacks visible artwork");
    Require([shadedBitmap colorAtX:3 y:3].alphaComponent == 0, @"", "artwork painted outside the icon");
}

// Across the central part of the silhouette, a closed laptop needs a low,
// horizontal cover and a full-point seam, even when its surface is lit.
static void VerifyLid(NSBitmapImageRep *image)
{
    int center = (int)image.pixelsWide / 2;
    for (int x = center - 16; x < center + 16; x++) {
        const uint8_t *pixel = image.bitmapData + 4 * x;
        const NSInteger stride = image.bytesPerRow;
        for (int y = 0; y < 17; ++y) {
            Require(pixel[y * stride + 3] == 0, @"", "screen or glow above the closed cover");
        }
        Require(pixel[19 * stride + 3] > 160 && pixel[32 * stride + 3] > 190, @"", "cover tilted or missing");
        Require(pixel[33 * stride + 3] == 0 && pixel[34 * stride + 3] == 0, @"", "seam disappeared");
        Require(pixel[36 * stride + 3] > 230, @"", "base missing");
    }
}

// A wider computer cannot stand in for the theme. Each margin needs
// visible scenery beyond the base, separated from the top of the bezel.
static void VerifyLandscape(NSBitmapImageRep *image)
{
    NSInteger width = image.pixelsWide;
    for (int side = 0; side < 2; side++) {
        int visible = 0;
        for (int y = 0; y < 36; y++) {
            const uint8_t *row = image.bitmapData + y * image.bytesPerRow;
            for (int d = 0; d < 30; d++) {
                int x = side ? (int)width - 1 - d : d;
                visible += row[4 * x + 3] > 45;
            }
        }
        Require(visible >= 60, @"", "empty landscape beside the laptop");
    }
    const uint8_t *top = image.bitmapData + 2 * image.bytesPerRow;
    Require(top[4 * 29 + 3] < 128 && top[4 * (width - 30) + 3] < 128, @"", "oversized display");
}

// Compare the pixels AppKit actually receives. Different frame indices alone
// do not prove that the landscape is visible on the narrow side of a timer.
static int ChangedPixels(NSBitmapImageRep *left, NSBitmapImageRep *right, BOOL marginsOnly)
{
    Require(left && right && left.pixelsWide == right.pixelsWide && left.pixelsHigh == right.pixelsHigh,
            @"", "missing or resized frame");
    int changed = 0;
    for (NSInteger y = 0; y < left.pixelsHigh; ++y) {
        const uint8_t *a = left.bitmapData + y * left.bytesPerRow;
        const uint8_t *b = right.bitmapData + y * right.bytesPerRow;
        for (NSInteger x = 0; x < left.pixelsWide; ++x, a += 4, b += 4) {
            if (marginsOnly && x >= 32 && x < left.pixelsWide - 32) {
                continue;
            }
            if (abs(a[0] - b[0]) + abs(a[1] - b[1]) + abs(a[2] - b[2]) >= 60) {
                ++changed;
            }
        }
    }
    return changed;
}

// Average each 2x2 Retina cell and remove colour before comparing the four
// combinations. A different hue or a one-pixel highlight alone is not enough.
static int GrayAtPoint(NSBitmapImageRep *image, NSInteger x, NSInteger y, int background)
{
    int sum = 0;
    for (int dy = 0; dy < 2; ++dy) {
        const uint8_t *p = image.bitmapData + (2 * y + dy) * image.bytesPerRow + x * 8;
        for (int dx = 0; dx < 2; ++dx, p += 4) {
            sum += (54 * p[0] + 183 * p[1] + 19 * p[2]) / 256 + background * (255 - p[3]) / 255;
        }
    }
    return sum / 4;
}

static int ChangedPoints(NSBitmapImageRep *left, NSBitmapImageRep *right, int background)
{
    int changed = 0;
    for (int y = 0; y < 20; ++y) {
        for (int x = 0; x < left.pixelsWide / 2; ++x) {
            int delta = GrayAtPoint(left, x, y, background) - GrayAtPoint(right, x, y, background);
            changed += abs(delta) >= 55;
        }
    }
    return changed;
}

// Check large shapes after blurring away the seam, individual flakes and colour.
static int ChangedBlocks(NSBitmapImageRep *left, NSBitmapImageRep *right, int background)
{
    int changed = 0;
    int center = (int)left.pixelsWide / 4;
    int halfWidth = center == CompactArtWidth / 2 ? 14 : 16;
    for (int y = 0; y < 20; y += 4) {
        for (int x = center - halfWidth; x < center + halfWidth; x += 4) {
            int difference = 0;
            for (int i = 0; i < 16; ++i) {
                difference += GrayAtPoint(left, x + i % 4, y + i / 4, background) -
                              GrayAtPoint(right, x + i % 4, y + i / 4, background);
            }
            changed += abs(difference) >= 16 * 35;
        }
    }
    return changed;
}

// Measure the surface either side of the session symbol at actual menu size.
// A change of halo, glyph or isolated reflection cannot light both bands.
static void VerifyDisplaySurface(NSBitmapImageRep *unlit, NSBitmapImageRep *lit, BOOL closed, BOOL dark)
{
    int center = (int)lit.pixelsWide / 4;
    int background = dark ? 43 : 222;
    int firstRow = closed ? 11 : 2;
    int endRow = closed ? 16 : 5;
    for (int side = -1; side <= 1; side += 2) {
        int contrast = 0;
        for (int y = firstRow; y < endRow; ++y) {
            for (int offset = 9; offset < 12; ++offset) {
                int x = center + side * offset;
                contrast += GrayAtPoint(lit, x, y, background) - GrayAtPoint(unlit, x, y, background);
            }
        }
        Require((dark ? contrast : -contrast) >= 14 * 3 * (endRow - firstRow), @"",
                "display request does not light both sides of the surface at 1x");
    }
}

// A flattening screen only moves down. A closing lid turns through an
// edge-on view of the keyboard, then shows the outside of its cover.
static void VerifyHinge(AmphetamineStatusItem *host)
{
    void *handle = (__bridge void *)host;
    for (int compact = 0; compact < 2; ++compact) {
        State state = compact ? Timed : Endless;
        for (Theme theme = Winter; theme < ThemeCount; ++theme) {
            for (int lit = 0; lit < 2; ++lit) {
                @autoreleasepool {
                    int highest = 40, lowest = 0, last = -1;
                    double previousSize = foldSymbolHeight(0);
                    NSBitmapImageRep *edge = nil;
                    for (int step = 0; step <= PoseSteps; step++) {
                        double size = foldSymbolHeight(ease((double)step / PoseSteps));
                        Require(size <= previousSize && previousSize - size <= 1.15, @"", "symbol jumped at hinge");
                        previousSize = size;
                        amphetamine_status_item_show_fold(handle, state, theme, lit | 2, 8, compact, 0, 0, step, -1, 0);
                        NSBitmapImageRep *image = host.preview;
                        int y = 0, x = (int)image.pixelsWide / 2;
                        while (y < 40 && image.bitmapData[y * image.bytesPerRow + x * 4 + 3] < 90) {
                            y++;
                        }
                        Require(y < 28 && (last < 0 || abs(last - y) <= 4), @"", "lid jumped between poses");
                        highest = MIN(highest, y);
                        if (y > lowest) {
                            edge = image;
                            lowest = y;
                        }
                        last = y;
                    }
                    Require(highest <= 2 && last >= 17 && last <= 18 && lowest - last >= 4, @"", "lid just shrank vertically");
                    VerifyLid(host.preview);
                    // At the turn there must be two rows of keys separated by metal.
                    // The gap is half a point tall. Sample it at native 2x.
                    int centre = (int)edge.pixelsWide / 2;
                    int first = 0, second = 0;
                    for (int x = centre - 18; x < centre + 18; ++x) {
                        const uint8_t *gap = edge.bitmapData + 28 * edge.bytesPerRow + x * 4;
                        for (int c = 0; c < 3; c++) {
                            first += gap[c] - gap[c - edge.bytesPerRow];
                            second += gap[c] - gap[c + 2 * edge.bytesPerRow];
                        }
                    }
                    Require(abs(first) >= 36 * 3 * 20 && abs(second) >= 36 * 3 * 20 && first * second > 0,
                            @"", "no exposed keyboard during the turn");
                    // Retarget in the opposite direction. At any given pose the
                    // same visible options must yield exactly the same artwork.
                    int pose = PoseSteps * 3 / 4;
                    amphetamine_status_item_show_fold(handle, state, theme, lit, 8, compact, 0, 0, pose, -1, 0);
                    NSBitmapImageRep *opening = host.preview;
                    amphetamine_status_item_show_fold(handle, state, theme, lit | 2, 8, compact, 0, 0, pose, -1, 0);
                    Require(ChangedPixels(opening, host.preview, NO) == 0, @"", "a reversal changed the visible pose");
                }
            }
        }
    }
}

// A failed option remains visible even when the lid is edge-on. Sample
// the amber backing in a cool palette, where no other element uses it.
static void VerifyWarningDuringFold(void)
{
    for (int wide = 0; wide < 2; ++wide) {
        for (int step = 0; step <= PoseSteps; step++) {
            Look look = {.state = wide ? Endless : Timed, .theme = Winter, .dark = YES, .warning = YES,
                         .wide = wide, .lid = ease((double)step / PoseSteps), .fraction = .5};
            NSBitmapImageRep *image = (NSBitmapImageRep *)RenderFoldArtwork(look).representations.firstObject;
            int rows = 0;
            for (int y = 0; y < image.pixelsHigh; y++) {
                const uint8_t *row = image.bitmapData + y * image.bytesPerRow;
                for (int x = (int)image.pixelsWide / 2; x < image.pixelsWide; x++) {
                    const uint8_t *pixel = row + 4 * x;
                    if (pixel[0] > 220 && pixel[1] > 140 && pixel[1] < 195 && pixel[2] < 110) {
                        ++rows;
                        break;
                    }
                }
            }
            Require(rows >= 12, @"", "partial protection warning cut off by lid");
        }
    }
}

static void VerifyThemeCache(AmphetamineStatusItem *host)
{
    // Bit 3 of the theme index must not overlap the display flag.
    ShowFixture(host, Endless, Winter, 1, 0, 0);
    NSBitmapImageRep *winter = host.preview;
    ShowFixture(host, Endless, Sakura, 1, 0, 0);
    Require(ChangedPixels(winter, host.preview, YES) >= 60, @"", "new theme reused an older theme's cache");
    NSBitmapImageRep *lit = host.preview;
    ShowFixture(host, Endless, Sakura, 0, 0, 0);
    Require(ChangedPixels(lit, host.preview, NO) >= 120, @"", "display toggle lost in the theme index");
    // Bit 4 of themes 16 and 17 must be distinct from the display flag.
    const Theme oldThemes[] = {Winter, Night}, newThemes[] = {Balloon, Ink};
    for (int i = 0; i < 2; ++i) {
        ShowFixture(host, Endless, oldThemes[i], 1, 0, 0);
        NSBitmapImageRep *old = host.preview;
        ShowFixture(host, Endless, newThemes[i], 0, 0, 0);
        NSBitmapImageRep *added = host.preview;
        Require(ChangedPixels(old, added, YES) >= 60, @"", "theme bit 4 overlapped the display flag");
        ShowFixture(host, Endless, newThemes[i], 1, 0, 0);
        Require(ChangedPixels(added, host.preview, NO) >= 120, @"", "new palette hid the display toggle");
    }
}

// The top of the screen and the low rear edge each need a readable
// silhouette, independent of the scene, symbol and countdown.
static void VerifyOptionOutline(NSBitmapImageRep *image, BOOL closed, BOOL lit, BOOL dark)
{
    int center = (int)image.pixelsWide / 4;
    int background = dark ? 43 : 222;
    int firstRow = closed ? 9 : 0;
    int endRow = closed ? 11 : 3;
    int minimum = dark ? 48 : (closed ? 33 : 20);
    if (lit) {
        minimum = dark || closed ? 95 : 40;
    }
    for (int side = -1; side <= 1; side += 2) {
        int upper = 0, front = 0;
        for (int offset = 9; offset < 13; ++offset) {
            for (int y = firstRow; y < endRow; ++y) {
                upper += GrayAtPoint(image, center + side * offset, y, background) - background;
            }
            if (closed && !lit) {
                for (int y = 15; y < 17; ++y) {
                    front += GrayAtPoint(image, center + side * offset, y, background) - background;
                }
            }
        }
        Require((dark ? upper : -upper) >= 4 * (endRow - firstRow) * minimum, @"",
                "upper outline fades into the menu bar at 1x");
        if (closed && !lit) {
            Require((dark ? front : -front) >= 8 * (dark ? 55 : 42), @"",
                    "unlit front edge fades into the menu bar at 1x");
        }
    }
}

static void VerifyOptionContrast(Look look)
{
    NSBitmapImageRep *images[4];
    for (int mask = 0; mask < 4; ++mask) {
        look.lid = (mask & 2) != 0;
        look.display = mask & 1;
        images[mask] = (NSBitmapImageRep *)RenderFoldArtwork(look).representations.firstObject;
        VerifyOptionOutline(images[mask], look.lid, look.display, look.dark);
        if (look.lid) {
            VerifyLid(images[mask]);
        }
        for (int previous = 0; previous < mask; ++previous) {
            int background = look.dark ? 43 : 222;
            Require(ChangedPoints(images[mask], images[previous], background) >= 120, @"",
                    "options indistinguishable in grayscale at 1x");
            Require(ChangedBlocks(images[mask], images[previous], background) >= 5, @"",
                    "only fine details distinguish the options");
        }
    }
    VerifyDisplaySurface(images[0], images[1], NO, look.dark);
    VerifyDisplaySurface(images[2], images[3], YES, look.dark);
}

// At 1x the power condition must survive even on the low cover. Count
// only its own segment, never the offset of the glyph or colour alone.
static void VerifyMainsContrast(void)
{
    for (Theme theme = Winter; theme < ThemeCount; theme++) {
        for (int dark = 0; dark < 2; dark++) {
            for (int compact = 0; compact < 2; compact++) {
                for (State state = Endless; state <= Process; state++) @autoreleasepool {
                    int background = dark ? 43 : 222;
                    NSBitmapImageRep *withPower[4];
                    for (int mask = 0; mask < 4; mask++) {
                        Look s = {.state = state, .theme = theme, .dark = dark, .wide = !compact, .display = mask & 1,
                                  .lid = (mask & 2) != 0, .phase = .375, .fraction = .56};
                        NSBitmapImageRep *plain = (NSBitmapImageRep *)RenderFoldArtwork(s).representations.firstObject;
                        s.mains = 1;
                        NSBitmapImageRep *power = (NSBitmapImageRep *)RenderFoldArtwork(s).representations.firstObject;
                        withPower[mask] = power;
                        int visible = 0;
                        for (int y = 0; y < 17; y++) {
                            for (int x = 0; x < (compact ? 9 : 28); x++) {
                                visible += abs(GrayAtPoint(plain, x, y, background) -
                                               GrayAtPoint(power, x, y, background)) >= 55;
                            }
                        }
                        Require(visible >= (s.lid ? 20 : 48), @"", "mains is only a fine detail at 1x");
                        for (int other = 0; other < mask; other++) {
                            Require(ChangedPoints(power, withPower[other], background) >= 120 &&
                                    ChangedBlocks(power, withPower[other], background) >= 5, @"",
                                    "power condition obscured the display or lid");
                        }
                        if (s.lid) {
                            VerifyLid(power);
                        }
                    }
                }
            }
        }
    }
}

static void VerifySessionTransition(AmphetamineStatusItem *host)
{
    void *handle = (__bridge void *)host;
    amphetamine_status_item_show_fold(handle, Endless, Winter, 11, 16, 0, 0, 0, -1, -1, 0);
    NSBitmapImageRep *active = host.preview;
    amphetamine_status_item_show_fold(handle, Pause, Winter, 0, 16, 0, 0, 0, -1, -1, 0);
    NSBitmapImageRep *paused = host.preview;
    amphetamine_status_item_show_fold(handle, Waiting, Winter, 11, 16, 0, 0, 0, -1, -1, 0);
    NSBitmapImageRep *pending = host.preview;
    amphetamine_status_item_show_fold_v2(handle, Pause, Winter, 0, 16, 0, 0, 0, 24, 24, 0, 24, Waiting, 0);
    Require(ChangedPixels(pending, host.preview, NO) == 0, @"", "slow release skipped the lit waiting pose");
    amphetamine_status_item_show_fold_v2(handle, Pause, Winter, 0, 16, 0, 0, 0, 24, 24, 0, 24, Endless, 0);
    Require(ChangedPixels(active, host.preview, NO) == 0, @"", "pause dropped the confirmed cover on its first frame");
    VerifyLid(host.preview);
    amphetamine_status_item_show_fold_v2(handle, Pause, Winter, 0, 16, 0, 0, 0, 24, 12, 0, 14, Endless, 6);
    VerifyLid(host.preview);
    Require(ChangedPixels(active, host.preview, NO) > 60, @"", "paused light did not fade");
    amphetamine_status_item_show_fold_v2(handle, Pause, Winter, 0, 16, 0, 0, 0, 0, 0, 0, 0, Endless, 24);
    Require(ChangedPixels(paused, host.preview, NO) == 0, @"", "last pause pose did not match rest");
    amphetamine_status_item_show_fold_v2(handle, Endless, Winter, 11, 16, 0, 0, 0, 0, 0, 0, 0, Pause, 0);
    Require(ChangedPixels(paused, host.preview, NO) == 0, @"", "resume skipped the paused pose");
    amphetamine_status_item_show_fold_v2(handle, Endless, Winter, 11, 16, 0, 0, 0, -1, 0, 0, -1, Pause, 20);
    VerifyLid(host.preview);
    Require(ChangedPixels(active, host.preview, NO) > 60, @"", "cover illuminated before it settled");
    amphetamine_status_item_show_fold_v2(handle, Endless, Winter, 11, 16, 0, 0, 0, -1, -1, 0, -1, Pause, -1);
    NSBitmapImageRep *settled = host.preview;
    Require(ChangedPixels(active, settled, NO) == 0, @"", "intermediate pose contaminated the cache");
    amphetamine_status_item_show_fold_v2(handle, Pause, Forest, 0, 16, 0, 0, 0, 0, 0, 0, 25, Pause, 0);
    amphetamine_status_item_show_fold_v2(handle, Pause, Forest, 0, 16, 0, 0, 0, 0, 0, 0, 0, Restore + 1, 0);
    amphetamine_status_item_show_fold_v2(handle, Pause, Forest, 0, 16, 0, 0, 0, 0, 0, 0, 0, Pause, -2);
    Require(host.preview == settled, @"", "invalid extended frame accepted");
}

static void VerifyHiddenCountdown(void)
{
    for (Theme theme = Winter; theme < ThemeCount; ++theme) {
        for (int dark = 0; dark < 2; ++dark) {
            Look look = {.state = Timed, .theme = theme, .dark = dark, .wide = YES, .lid = 1};
            NSBitmapImageRep *previous = nil;
            for (int step = 0; step <= 2; ++step) {
                look.fraction = 1 - step * .5;
                NSBitmapImageRep *image = (NSBitmapImageRep *)RenderFoldArtwork(look).representations.firstObject;
                if (previous) {
                    Require(ChangedPixels(previous, image, YES) >= 12, @"", "hidden countdown froze the scenery");
                }
                previous = image;
            }
        }
    }
}

static void VerifyNewThemeLoops(void)
{
    for (Theme theme = Rain; theme < ThemeCount; ++theme) {
        for (int dark = 0; dark < 2; ++dark) @autoreleasepool {
            Look look = {.state = Timed, .theme = theme, .dark = dark, .wide = YES,
                         .display = 1, .lid = 1, .fraction = .5};
            NSBitmapImageRep *frames[SceneFrames];
            for (int step = 0; step < SceneFrames; ++step) {
                look.phase = (double)step / SceneFrames;
                frames[step] = (NSBitmapImageRep *)RenderFoldArtwork(look).representations.firstObject;
            }
            int nextStepMax = 0;
            int oneSecondMin = INT_MAX;
            for (int step = 0; step < SceneFrames; ++step) {
                if (step + 1 < SceneFrames) {
                    int adjacent = ChangedPixels(frames[step], frames[step + 1], YES);
                    nextStepMax = MAX(nextStepMax, adjacent);
                }
                int second = ChangedPixels(frames[step], frames[(step + SceneFrames / 4) % SceneFrames], YES);
                oneSecondMin = MIN(oneSecondMin, second);
            }
            Require(oneSecondMin >= 48, @"", "new motif is static within one second");
            int seam = ChangedPixels(frames[SceneFrames - 1], frames[0], YES);
            Require(seam <= nextStepMax + 8, @"", "new motif jumped at the loop boundary");
            Require(nextStepMax <= oneSecondMin + 20, @"", "new motif jumped during the loop");
        }
    }
}

// Hold the landscape still and switch just the display request. A hard
// inversion of the glyph can flash even when the surface fades smoothly.
static void VerifyLightTransition(AmphetamineStatusItem *host, State state, Theme theme, int compact, BOOL dark)
{
    for (int closed = 0; closed <= 1; ++closed) {
        NSBitmapImageRep *previous = nil;
        for (int step = 0; step <= PoseSteps; ++step) {
            amphetamine_status_item_show_fold((__bridge void *)host, state, theme, 1 | (closed << 1),
                                              10, compact, 0, 0, -1, step, 0);
            NSBitmapImageRep *image = host.preview;
            if (closed) {
                VerifyLid(image);
            }
            if (previous) {
                int center = (int)image.pixelsWide / 4;
                int background = dark ? 43 : 222;
                for (int y = closed ? 10 : 2; y < 17; ++y) {
                    for (int x = center - 12; x < center + 12; ++x) {
                        int delta = GrayAtPoint(image, x, y, background) - GrayAtPoint(previous, x, y, background);
                        Require(abs(delta) < 100, @"", "display transition flashed or swept across the symbol");
                    }
                }
            }
            previous = image;
        }
    }
}

static void VerifySceneMotion(AmphetamineStatusItem *host, int options)
{
    void *handle = (__bridge void *)host;
    for (Theme theme = Winter; theme < ThemeCount; ++theme) {
        for (State state = Endless; state <= Restore; ++state) {
            for (int compact = 0; compact <= 1; ++compact) {
                @autoreleasepool {
                    if (!options && active(state)) {
                        BOOL dark = [host.item.button.appearance.name isEqualToString:NSAppearanceNameDarkAqua];
                        for (int i = 0; i < 8; ++i) {
                            Look look = {.state = state, .theme = theme, .wide = !compact, .dark = dark,
                                         .fraction = .5, .phase = i / 8., .hover = i % 2};
                            VerifyOptionContrast(look);
                            if (theme == Glass) {
                                look.opaqueGlass = YES;
                                VerifyOptionContrast(look);
                            }
                        }
                        VerifyLightTransition(host, state, theme, compact, dark);
                    }
                    amphetamine_status_item_show_fold(handle, state, theme, options, 10, compact, 0, 0, -1, -1, 0);
                    NSBitmapImageRep *start = host.preview;
                    if (!compact) {
                        VerifyLandscape(start);
                    }
                    amphetamine_status_item_show_fold(handle, state, theme, options, 10, compact, FrameLift, 0, -1, -1, 0);
                    Require(ChangedPixels(start, host.preview, NO) >= 30, @"", "hover is invisible");
                    if (active(state) || state == Idle || state == Waiting) {
                        amphetamine_status_item_show_fold(handle, state, theme, options, 10, compact, 0, SceneFrames / 2, -1, -1, 0);
                        Require(ChangedPixels(start, host.preview, NO) >= 30, @"", "motion is invisible");
                    }
                    amphetamine_status_item_show_fold(handle, state, theme, options, 10, compact, 0, 0, -1, -1, 0);
                    Require(start == host.preview, @"", "scene did not reuse its first frame");
                }
            }
        }
    }
}

static void VerifyTimerTransition(AmphetamineStatusItem *host)
{
    NSStatusBarButton *button = host.item.button;
    [NSApplication sharedApplication];
    NSWindow *window = [[NSWindow alloc] initWithContentRect:button.frame
                                                   styleMask:NSWindowStyleMaskBorderless
                                                     backing:NSBackingStoreBuffered
                                                       defer:NO];
    [window.contentView addSubview:button];
    button.wantsLayer = YES;
    Require(button.layer != nil, @"", "animation fixture needs a backing layer");
    void *handle = (__bridge void *)host;
    SetTimer(host, @"1:00:00", YES);
    amphetamine_status_item_set_text(handle, NULL, "59:59", 1, 1);
    BOOL reduced = NSWorkspace.sharedWorkspace.accessibilityDisplayShouldReduceMotion;
    Require(([button.layer animationForKey:@"transition"] != nil) == !reduced, @"59:59", "format transition");
    [button.layer removeAnimationForKey:@"transition"];
    amphetamine_status_item_set_text(handle, NULL, "59:58", 1, 1);
    Require(![button.layer animationForKey:@"transition"], @"59:58", "ordinary tick started an animation");
    SetTimer(host, @"10:00", YES);
    amphetamine_status_item_set_text(handle, NULL, "9:59", 1, 1);
    Require(![button.layer animationForKey:@"transition"], @"9:59", "minute digit change faded the button");
    SetTimer(host, @"1:00:00", YES);
    Require(![button.layer animationForKey:@"transition"], @"1:00:00", "disabled motion still animated");
    [button removeFromSuperview];
}

static int PaintedPixels(NSStatusBarButton *button, NSRect region)
{
    NSBitmapImageRep *shot = [button bitmapImageRepForCachingDisplayInRect:button.bounds];
    [button cacheDisplayInRect:button.bounds toBitmapImageRep:shot];
    int pixels = 0;
    CGFloat ratio = shot.pixelsWide / NSWidth(button.bounds);
    for (int x = ceil(NSMinX(region) * ratio); x < floor(NSMaxX(region) * ratio); ++x) {
        for (int y = 0; y < shot.pixelsHigh; ++y) {
            if ([shot colorAtX:x y:y].alphaComponent > .4) {
                ++pixels;
            }
        }
    }
    return pixels;
}

static void VerifyLayeredButton(AmphetamineStatusItem *host)
{
    NSStatusBarButton *button = host.item.button;
    NSWindow *window = [[NSWindow alloc] initWithContentRect:button.frame
                                                   styleMask:NSWindowStyleMaskBorderless
                                                     backing:NSBackingStoreBuffered
                                                       defer:NO];
    [window.contentView addSubview:button];
    button.wantsLayer = YES;
    NSAppearance *original = button.appearance;
    button.appearance = [NSAppearance appearanceNamed:NSAppearanceNameDarkAqua];
    [host motionChanged:nil];
    StatusArtworkView *art = nil;
    void *handle = (__bridge void *)host;
    for (NSString *timer in @[ @"", @"1:00:00", @"59:59", @"9:59", @"" ]) {
        int compact = timer.length > 0;
        State state = compact ? Timed : Endless;
        Theme theme = compact ? Glass : Winter;
        amphetamine_status_item_show_fold(handle, state, theme, 3, 10, compact, 0, 3, -1, -1, 0);
        NSRect title = SetTimer(host, timer, YES);
        NSRect image = [button.cell imageRectForBounds:button.bounds];
        Require(button.subviews.count == 1 && [button.subviews.firstObject isKindOfClass:StatusArtworkView.class],
                timer, "expected one hosted image");
        Require(!art || art == button.subviews.firstObject, timer, "recreated artwork view");
        art = (StatusArtworkView *)button.subviews.firstObject;
        Require(NSEqualRects(image, art.frame) && art.layer.contents && [art hitTest:NSMakePoint(5, 5)] == nil &&
                !art.isAccessibilityElement, timer, "misplaced or interactive artwork");
        NSPoint centre = [button convertPoint:NSMakePoint(NSMidX(image), NSMidY(image)) toView:button.superview];
        Require([button hitTest:centre] == button, timer, "the image changed the button hit target");
        Require(PaintedPixels(button, image) > 85, timer, "empty artwork slot");
        if (compact) {
            Require(!NSIntersectsRect(title, art.frame) && PaintedPixels(button, title) > 45,
                    timer, "hosted artwork obscured the timer");
        }
        NSImage *slot = button.image;
        id pixels = art.layer.contents;
        amphetamine_status_item_show_fold(handle, state, theme, 3, 10, compact, FrameLift, 27, -1, -1, 0);
        Require(art.layer.contents != pixels && slot == button.image && NSEqualRects(image, art.frame),
                timer, "animation did not update only the hosted contents");
        Require(![art.layer animationForKey:@"contents"], timer, "implicit fade on each tick");
    }
    NSBitmapImageRep *night = host.preview;
    button.appearance = [NSAppearance appearanceNamed:NSAppearanceNameAqua];
    [host motionChanged:nil];
    Require(ChangedPixels(night, host.preview, NO) > 120 && art.art.representations.firstObject == host.preview,
            @"", "the hosted image did not follow the bar appearance");
    button.appearance = original;
    [host motionChanged:nil];
    [button removeFromSuperview];
    ShowFixture(host, Idle, Winter, 0, 0, 0);
    Require(!art.superview && button.image.representations.firstObject == host.preview,
            @"", "detached button lost its bitmap fallback");
}

static void VerifyFold(AmphetamineStatusItem *host)
{
    NSStatusBarButton *button = host.item.button;
    ShowFixture(host, Endless, Forest, 0, 0, 0);
    NSImage *open = button.image;
    int32_t width, stride;
    const uint8_t *preview = amphetamine_status_item_preview_v2((__bridge void *)host, -1, &width, &stride);
    Require(preview && width == 144 && stride >= 576 && preview[20 * stride + 4 * 72 + 3] > 230, @"",
            "missing or misaligned preview");
    Require(NSEqualSizes(open.size, NSMakeSize(72, 20)), @"", "panorama image size");
    void *handle = (__bridge void *)host;
    for (Theme theme = Winter; theme < ThemeCount; ++theme) {
        const uint8_t *tile = amphetamine_status_item_preview_v2(handle, theme, &width, &stride);
        Require(tile && width == 60 && tile[20 * stride + 4 * 30 + 3] > 100, @"", "empty theme tile");
        Require(button.image == open && host.preview.bitmapData == preview, @"", "tile replaced live artwork");
    }
    Require(!amphetamine_status_item_preview_v2(handle, ThemeCount, &width, &stride) &&
                !amphetamine_status_item_preview_v2(handle, -2, &width, &stride), @"", "invalid palette was drawn");
    ShowFixture(host, Endless, Forest, 0, FrameLift, 1);
    Require(button.image != open, @"", "hover or scene did not change");
    ShowFixture(host, Endless, Forest, 0, 0, 0);
    Require(button.image == open, @"", "cached scene was rerendered");
    ShowFixture(host, Endless, Forest, 2, 0, 0);
    Require(button.image != open && NSEqualSizes(button.image.size, open.size), @"",
            "closed lid geometry or cache");
    NSImage *closed = button.image;
    amphetamine_status_item_show_fold(handle, Endless, Forest, 2, 12, 0, 0, 0, PoseSteps / 2, -1, 0);
    Require(ChangedPixels((NSBitmapImageRep *)closed.representations.firstObject, host.preview, NO) >= 30,
            @"", "lid pose ignored");
    amphetamine_status_item_show_fold(handle, Endless, Forest, 2, 12, 0, 0, 0, -1, PoseSteps / 2, 0);
    Require(ChangedPixels((NSBitmapImageRep *)closed.representations.firstObject, host.preview, NO) >= 30,
            @"", "display pose ignored");
    ShowFixture(host, Endless, Forest, 2, 0, 0);
    Require(button.image == closed, @"", "pose replaced cached endpoint");
    amphetamine_status_item_show_fold(handle, Endless, Forest, 2, 12, 0, 0, 0, -2, PoseSteps + 1, 0);
    Require(button.image == closed, @"", "invalid pose replaced artwork");
    ShowFixture(host, Endless, Forest, 0, 0, SceneFrames);
    Require(button.image == closed, @"", "invalid frame replaced artwork");

#if HAS_GLASS_SDK
    NSView *parent = [[NSView alloc] initWithFrame:button.frame];
    // Offscreen AppKit still needs a backing window to rasterize the title.
    [NSApplication sharedApplication];
    NSWindow *window = [[NSWindow alloc] initWithContentRect:button.frame
                                                   styleMask:NSWindowStyleMaskBorderless
                                                     backing:NSBackingStoreBuffered
                                                       defer:NO];
    window.contentView = parent;
    [parent addSubview:button];
    ShowFixture(host, Endless, Glass, 2, 0, -1);
    preview = amphetamine_status_item_preview_v2((__bridge void *)host, -1, &width, &stride);
    Require(preview && width == 60 && preview[25 * stride + 4 * 30 + 3] > 100, @"", "empty glass preview");
    if (!GlassNeedsOpaqueFallback()) {
        Require(parent.subviews.count == 2 && !button.subviews.count &&
                    [parent.subviews.firstObject isKindOfClass:StatusGlassBacking.class],
                @"", "expected a single glass backing");
        StatusGlassBacking *backing = (StatusGlassBacking *)parent.subviews.firstObject;
        if (@available(macOS 26.0, *)) {
            Require([backing.material isKindOfClass:NSGlassEffectView.class], @"", "expected native material");
        }
        Require([backing hitTest:NSMakePoint(10, 10)] == nil, @"", "glass swallowed the click");
        ShowFixture(host, Endless, Glass, 2, FrameLift, -1);
        Require(parent.subviews.firstObject == backing, @"", "hover recreated glass");
        ShowFixture(host, Timed, Glass, 2, 0, -1);
        for (NSString *timer in @[ @"24:00:00", @"1:00:00", @"59:59", @"10:00", @"9:59" ]) {
            NSRect digits = SetTimer(host, timer, YES);
            Require(PaintedPixels(button, digits) > 45, timer, "no timer on glass");
            Require(!NSIntersectsRect(backing.frame, digits) && button.image.representations.count, timer,
                    "glass obstructed the title");
        }
        ShowFixture(host, Idle, Glass, 0, 0, -1);
        Require(backing.superview == nil, @"", "glass stayed after session stopped");
    } else {
        Require(button.subviews.count == 0 && button.image.representations.count > 0, @"",
                "opaque accessibility fallback");
    }
    [button removeFromSuperview];
#endif
}

#import "MacEnergyTests.h"

int main(void)
{
    @autoreleasepool {
        TestStatusItem *item = [TestStatusItem new];
        item.length = StatusItemWidth;
        item.fixtureButton = [[NSStatusBarButton alloc] initWithFrame:NSMakeRect(0, 0, 80, 24)];
        item.button.title = @"";
        item.button.imagePosition = NSImageOnly;
        item.button.imageScaling = NSImageScaleNone;
        AmphetamineStatusItem *host = [AmphetamineStatusItem new];
        host.item = item;
        Require(item.button.window == nil && item.statusBar == nil, @"", "fixture must remain offscreen");
        VerifyAnchors(host);
        VerifyQuickClicks(host);
        host.motion = CountAppearance;
        [host motionChanged:nil];
        for (NSInteger i = 0; i < 60; i++) {
            [host observeValueForKeyPath:@"effectiveAppearance" ofObject:item.button change:@{} context:NULL];
            [host motionChanged:nil];
        }
        Require(AppearanceEvents == 1, @"", "unchanged appearance dispatched on every refresh");
        item.button.appearance = [NSAppearance appearanceNamed:NSAppearanceNameAqua];
        [host observeValueForKeyPath:@"effectiveAppearance" ofObject:item.button change:@{} context:NULL];
        int before = AppearanceEvents;
        item.button.appearance = [NSAppearance appearanceNamed:NSAppearanceNameDarkAqua];
        [host observeValueForKeyPath:@"effectiveAppearance" ofObject:item.button change:@{} context:NULL];
        Require(AppearanceEvents == before + 1, @"", "appearance change was missed");
        VerifyFoldPixels();
        VerifyMainsContrast();
        VerifySessionTransition(host);
        VerifyWarningDuringFold();
        VerifyHiddenCountdown();
        VerifyNewThemeLoops();
        VerifyFold(host);
        for (NSString *name in @[ NSAppearanceNameDarkAqua, NSAppearanceNameAqua ]) {
            item.button.appearance = [NSAppearance appearanceNamed:name];
            [host motionChanged:nil];
            VerifyHinge(host);
            VerifyThemeCache(host);
            for (int options = 0; options < 4; ++options) {
                VerifySceneMotion(host, options);
            }
        }

        ShowFixture(host, Idle, Forest, 0, 0, 0);
        NSRect hidden = SetTimer(host, @"", NO);
        ShowFixture(host, Idle, Forest, 0, 0, 0);
        NSRect idle = SetTimer(host, @"", YES);
        Require(NSEqualRects(hidden, idle), @"", "hiding digits shrank an idle panorama");
        ShowFixture(host, Timed, Forest, 0, 0, -1);
        NSRect reference = SetTimer(host, @"24:00:00", YES);
        NSRect image = [item.button.cell imageRectForBounds:item.button.bounds];
        for (NSString *timer in
             @[ @"01:00:00", @"1:00:00", @"59:59", @"10:00", @"9:59", @"0:00", @"99:59:59", @"100:00:00" ]) {
            NSRect text = SetTimer(host, timer, YES);
            Require(NSMinX(reference) == NSMinX(text), timer, "timer origin moved");
            Require(NSMinX([item.button.cell imageRectForBounds:item.button.bounds]) == NSMinX(image), timer,
                    "image origin moved when the number of digits changed");
        }
        VerifyTimerTransition(host);
        VerifyLayeredButton(host);
        VerifyMacEnergy();
        ShowFixture(host, Idle, Forest, 0, 0, 0);
        Require(NSEqualRects(idle, SetTimer(host, @"", YES)), @"", "symbol moved after stopping");
        ShowFixture(host, Timed, Forest, 3, 0, 0);
        Require(NSEqualRects(idle, SetTimer(host, @"", NO)), @"", "hidden countdown did not use the full scene");
        VerifyLandscape(host.preview);
        VerifyTrackedClicks();
        puts("PASS timer title pixels and layout, hosted artwork and fallback, hinge, panorama, 18 themes and cache, one-second motion and loop continuity, hover, lid and 1x option contrast, Fold cache and glass placement, contrast notifications, quick clicks, "
             "startup and multi-screen anchors");
    }
    return EXIT_SUCCESS;
}
