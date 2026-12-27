#import <AppKit/AppKit.h>
#import <QuartzCore/QuartzCore.h>
#include <math.h>
#include <stdint.h>
#import "FoldArtwork.h"

#if __has_include(<AppKit/NSGlassEffectView.h>)
#import <AppKit/NSGlassEffectView.h>
#define HAS_GLASS_SDK 1
#endif

typedef void (*StatusItemClick)(int32_t x, int32_t y, int32_t width, int32_t height);
typedef int32_t (*StatusItemQuickClick)(void);
typedef void (*StatusItemHover)(int32_t inside);
typedef void (*StatusItemMotion)(int32_t reduced);

// One cycle at rest and one on hover. Never retain the in-between poses.
enum {
    FrameLift = 6,
    SceneFrames = 48,
    PoseSteps = 24,
    ProgressSteps = 16,
    CacheFrames = SceneFrames * 2,
    StatusItemWidth = WideArtWidth + 8
};

typedef struct {
    int32_t state, theme, options, level, compact, hover, scene, lidPose, lightPose;
    int32_t mainsPose, fromState, blendStep;
} FoldFrame;

#if HAS_GLASS_SDK
@interface StatusGlassBacking : NSView
@property(nonatomic, readonly) NSView *material;
@property(nonatomic, assign) NSInteger tintKey;
- (void)applyLook:(Look)look;
@end

@implementation StatusGlassBacking
- (instancetype)initWithFrame:(NSRect)frame
{
    if (@available(macOS 26.0, *)) {
        self = [super initWithFrame:frame];
        if (self) {
            NSGlassEffectView *material = [[NSGlassEffectView alloc] initWithFrame:NSZeroRect];
            material.style = NSGlassEffectViewStyleClear;
            material.cornerRadius = 3.4;
            _material = material;
            [self addSubview:material];

            _tintKey = -1;
            self.autoresizingMask = NSViewMinXMargin | NSViewMaxXMargin | NSViewMinYMargin | NSViewMaxYMargin;
        }
        return self;
    }
    return nil;
}
- (BOOL)isFlipped
{
    return YES;
}
- (NSView *)hitTest:(NSPoint)point
{
    return nil;
}
- (BOOL)isAccessibilityElement
{
    return NO;
}
- (NSArray *)accessibilityChildren
{
    return @[];
}
- (void)applyLook:(Look)look
{
    if (@available(macOS 26.0, *)) {
        NSGlassEffectView *material = (NSGlassEffectView *)_material;
        CGFloat opacity = surfaceStrength(look);
        if (self.alphaValue != opacity) {
            self.alphaValue = opacity;
        }
        NSRect body = glassFrame(look);
        if (!NSEqualRects(material.frame, body)) {
            material.frame = body;
        }
        NSInteger tintKey = lround(look.hover * FrameLift) + (look.dark ? FrameLift + 1 : 0);
        if (self.tintKey != tintKey) {
            material.tintColor = alphaColor(tint(Glass, look.dark), .07 + .14 * look.hover);
            self.tintKey = tintKey;
        }
    }
}
@end
#endif

static BOOL GlassNeedsOpaqueFallback(void)
{
#if HAS_GLASS_SDK
    if (@available(macOS 26.0, *)) {
        NSWorkspace *workspace = NSWorkspace.sharedWorkspace;
        return workspace.accessibilityDisplayShouldReduceTransparency ||
               workspace.accessibilityDisplayShouldIncreaseContrast;
    }
#endif
    return YES;
}

static void FadeButton(NSStatusBarButton *button, double seconds)
{
    CATransition *fade = [CATransition animation];
    fade.type = kCATransitionFade;
    fade.duration = seconds;
    fade.timingFunction = [CAMediaTimingFunction functionWithName:kCAMediaTimingFunctionEaseInEaseOut];
    [button.layer addAnimation:fade forKey:@"transition"];
}

// Host only the image rect. Replacing NSButton.image on every weather tick
// also invalidates the title and sends the whole status button back to AppKit.
@interface StatusArtworkView : NSView
@property(nonatomic, strong) NSImage *art;
@end

@implementation StatusArtworkView
- (instancetype)initWithFrame:(NSRect)frame
{
    self = [super initWithFrame:frame];
    if (self) {
        // Set the layer before wantsLayer so this view owns the layer. The
        // status button's own backing layer remains managed by AppKit.
        self.layer = [CALayer layer];
        self.layer.contentsScale = 2;
        self.wantsLayer = YES;
    }
    return self;
}
- (NSView *)hitTest:(NSPoint)point
{
    return nil;
}
- (BOOL)isAccessibilityElement
{
    return NO;
}
- (void)drawRect:(NSRect)dirty
{
    // AppKit also renders the button into offscreen contexts without its layers.
    if (!NSGraphicsContext.currentContext.isDrawingToScreen) {
        [_art drawInRect:self.bounds fromRect:NSZeroRect operation:NSCompositingOperationSourceOver
                fraction:1 respectFlipped:YES hints:nil];
    }
}
@end

@interface AmphetamineStatusItem : NSObject
@property(nonatomic, strong) NSStatusItem *item;
@property(nonatomic, assign) StatusItemClick click;
@property(nonatomic, assign) StatusItemQuickClick quickClick;
@property(nonatomic, assign) StatusItemHover hover;
@property(nonatomic, assign) StatusItemMotion motion;
@property(nonatomic, strong) NSTrackingArea *trackingArea;
@property(nonatomic, assign) BOOL pointerInside;
@property(nonatomic, strong) NSBitmapImageRep *preview;
@property(nonatomic, strong) NSPanel *feedback;
@property(nonatomic, strong) NSTimer *feedbackTimer;
- (void)configureClicks:(NSStatusBarButton *)button;
- (void)pressed:(NSStatusBarButton *)button;
- (void)showFrame:(FoldFrame)frame transition:(BOOL)transition;
- (void)placeGlass;
- (void)placeArtwork;
- (void)removeArtwork;
- (void)removeGlass;
@end

// A freshly registered item can have a real NSWindow at the bottom of the
// screen before the menu bar owns its layout. Only accept its menu-bar band.
static BOOL IsMenuBarRect(NSRect rect, NSRect screen, CGFloat thickness)
{
    CGFloat topGap = NSMaxY(screen) - NSMaxY(rect);
    CGFloat baselineGap = NSMaxY(screen) - NSMinY(rect);
    return !NSIsEmptyRect(rect) && !NSIsEmptyRect(screen) && NSMinX(rect) >= NSMinX(screen) - 1 &&
           NSMaxX(rect) <= NSMaxX(screen) + 1 && topGap >= -1 &&
           baselineGap <= MAX(thickness, NSHeight(rect)) + 12;
}

// A status item can receive mouse-up before its window has a usable frame.
// Use the actual click on that display, never the temporary window at (0, 0).
static NSRect MenuBarClickRect(NSPoint point, NSRect screen, CGFloat thickness)
{
    CGFloat top = NSMaxY(screen);
    if (!isfinite(point.x) || !isfinite(point.y) || !isfinite(thickness) || thickness <= 0 ||
        point.x < NSMinX(screen) || point.x >= NSMaxX(screen) || point.y > top ||
        point.y < top - thickness - 12) {
        return NSZeroRect;
    }
    return NSMakeRect(floor(point.x), top - thickness, 1, thickness);
}

static void WriteMenuAnchor(NSRect rect, CGFloat primaryTop, int32_t *x, int32_t *y, int32_t *width, int32_t *height)
{
    // Avalonia.Native uses global AppKit points, reflected about the primary screen's top edge.
    *x = (int32_t)floor(NSMinX(rect));
    *y = (int32_t)floor(primaryTop - NSMaxY(rect));
    *width = (int32_t)ceil(NSMaxX(rect)) - *x;
    *height = (int32_t)ceil(primaryTop - NSMinY(rect)) - *y;
}

static BOOL ReadButtonBounds(NSStatusBarButton *button, int32_t *x, int32_t *y, int32_t *width, int32_t *height)
{
    NSWindow *window = button.window;
    NSScreen *primary = NSScreen.screens.firstObject;
    NSScreen *screen = window.screen;
    if (screen == nil || primary == nil) {
        return NO;
    }

    NSRect rect = [window convertRectToScreen:[button convertRect:button.bounds toView:nil]];
    if (!IsMenuBarRect(rect, screen.frame, NSStatusBar.systemStatusBar.thickness)) {
        return NO;
    }

    WriteMenuAnchor(rect, NSMaxY(primary.frame), x, y, width, height);
    return YES;
}

@implementation AmphetamineStatusItem {
    StatusArtworkView *_artwork;
    NSImage *__strong _artworkCache[CacheFrames];
    uint32_t _cacheBase;
    FoldFrame _frame;
    NSBitmapImageRep *_swatch;
    BOOL _hasFrame, _appearanceKnown, _dark, _opaqueGlass, _reducedMotion;
    NSAppearance *_appearance;
#if HAS_GLASS_SDK
    StatusGlassBacking *_glass;
#endif
}

- (void)placeGlass
{
#if HAS_GLASS_SDK
    if (_glass) {
        NSStatusBarButton *button = self.item.button;
        NSView *parent = button.superview;
        if (_glass.superview != parent) {
            [_glass removeFromSuperview];
            [parent addSubview:_glass positioned:NSWindowBelow relativeTo:button];
        }
        if (parent) {
            NSRect image = [button.cell imageRectForBounds:button.bounds];
            NSRect frame = [button convertRect:image toView:parent];
            if (!NSEqualRects(frame, _glass.frame)) {
                _glass.frame = frame;
            }
        }
    }
#endif
}

- (void)buttonResized:(__unused NSNotification *)notification
{
    [self placeArtwork];
    [self placeGlass];
}

- (void)placeArtwork
{
    if (_artwork) {
        NSStatusBarButton *button = self.item.button;
        NSRect image = [button.cell imageRectForBounds:button.bounds];
        if (!NSEqualRects(image, _artwork.frame)) {
            _artwork.frame = image;
        }
    }
}

- (void)removeArtwork
{
    [_artwork removeFromSuperview];
    _artwork = nil;
}

- (void)displayImage:(NSImage *)image inButton:(NSStatusBarButton *)button
{
    CGImageRef pixels = button.window && button.wantsLayer ? self.preview.CGImage : NULL;
    if (!pixels) {
        [self removeArtwork];
        if (button.image != image) {
            BOOL resized = !NSEqualSizes(button.image.size, image.size);
            button.image = image;
            if (resized) {
                [self placeGlass];
            }
        }
        return;
    }
    if (!_artwork || !NSEqualSizes(button.image.size, image.size)) {
        // Reserve the exact native image slot, including AppKit's gap to the digits.
        button.image = [[NSImage alloc] initWithSize:image.size];
        if (!_artwork) {
            _artwork = [[StatusArtworkView alloc] initWithFrame:NSZeroRect];
            [button addSubview:_artwork];
        }
        [self placeArtwork];
        [self placeGlass];
    }
    if (_artwork.art != image) {
        _artwork.art = image;
        [CATransaction begin];
        [CATransaction setDisableActions:YES];
        _artwork.layer.contents = (__bridge id)pixels;
        [CATransaction commit];
    }
}

- (void)removeGlass
{
#if HAS_GLASS_SDK
    [_glass removeFromSuperview];
    _glass = nil;
#endif
}

- (void)syncAppearance
{
    _appearance = self.item.button.effectiveAppearance;
    _dark = [[_appearance bestMatchFromAppearancesWithNames:@[ NSAppearanceNameAqua, NSAppearanceNameDarkAqua ]]
        isEqualToString:NSAppearanceNameDarkAqua];
    _opaqueGlass = GlassNeedsOpaqueFallback();
    _reducedMotion = NSWorkspace.sharedWorkspace.accessibilityDisplayShouldReduceMotion;
    _appearanceKnown = YES;
}

- (Look)lookForFrame:(FoldFrame)frame
{
    return (Look){
        .state = frame.state,
        .theme = frame.theme,
        .dark = _dark,
        .wide = !frame.compact,
        .display = frame.lightPose < 0 ? (frame.options & 1) != 0 : ease((double)frame.lightPose / PoseSteps),
        .lid = frame.lidPose >= 0 ? ease((double)frame.lidPose / PoseSteps)
                                  : (active(frame.state) || frame.state == Waiting) && (frame.options & 2),
        .fromState = frame.fromState,
        .outgoing = frame.blendStep < 0 ? 0 : 1 - ease((double)frame.blendStep / PoseSteps),
        .warning = (frame.options & 4) != 0,
        .mains = frame.mainsPose < 0 ? (frame.options & 8) != 0 : ease((double)frame.mainsPose / PoseSteps),
        .opaqueGlass = frame.theme == Glass && _opaqueGlass,
        .hover = (double)frame.hover / FrameLift,
        .fraction = (double)frame.level / ProgressSteps,
        .phase = (double)frame.scene / SceneFrames,
    };
}

// A theme tile is a static, compact rendering of the current session.
// Keep its pixels alive for the synchronous copy without touching the button or its animation cache.
- (NSBitmapImageRep *)swatchForTheme:(int32_t)theme
{
    if (!_hasFrame || (uint32_t)theme >= ThemeCount) {
        return nil;
    }
    FoldFrame still = _frame;
    still.theme = theme;
    still.hover = still.scene = 0;
    still.compact = 1;
    still.lidPose = still.lightPose = still.mainsPose = still.blendStep = -1;
    _swatch = (NSBitmapImageRep *)RenderFoldArtwork([self lookForFrame:still]).representations.firstObject;
    return _swatch;
}

- (void)showFrame:(FoldFrame)frame transition:(BOOL)transition
{
    NSStatusBarButton *button = self.item.button;
    if (!button) {
        return;
    }
    _frame = frame;
    _hasFrame = YES;
    if (!_appearanceKnown) {
        [self syncAppearance];
    }
    Look look = [self lookForFrame:frame];
    // State 3 bits, theme 5, options 4, level 5. Zero is the empty cache.
    _Static_assert(ThemeCount <= 32 && Restore < 8 && ProgressSteps < 32, "Expand the frame cache key");
    uint32_t base = 1u | frame.state << 1 | frame.theme << 4 | frame.options << 9 | frame.level << 13 |
                    look.wide << 18 | _dark << 19 | look.opaqueGlass << 20;
    if (_cacheBase != base) {
        for (NSInteger i = 0; i < CacheFrames; i++) {
            _artworkCache[i] = nil;
        }
        _cacheBase = base;
    }
    BOOL cache = frame.lidPose < 0 && frame.lightPose < 0 && frame.mainsPose < 0 && frame.blendStep < 0 &&
                 (frame.hover == 0 || frame.hover == FrameLift);
    NSInteger index = frame.scene + (frame.hover == 0 ? 0 : SceneFrames);
    NSImage *image = cache ? _artworkCache[index] : nil;
    if (!image) {
        image = RenderFoldArtwork(look);
        if (!image) {
            return;
        }
        if (cache) {
            _artworkCache[index] = image;
        }
    }
    self.preview = (NSBitmapImageRep *)image.representations.firstObject;
    if (transition && !_reducedMotion) {
        FadeButton(button, .24);
    }
    [self displayImage:image inButton:button];
#if HAS_GLASS_SDK
    if (look.theme == Glass && !look.opaqueGlass && hasSurface(look)) {
        if (!_glass) {
            _glass = [[StatusGlassBacking alloc] initWithFrame:NSZeroRect];
        }
        // Frame notifications, text changes and image slot changes lay out the
        // backing. A new menu bar parent can also appear without a resize.
        if (_glass.superview != button.superview) {
            [self placeGlass];
        }
        [_glass applyLook:look];
        return;
    }
#endif
    [self removeGlass];
}

- (void)motionChanged:(__unused NSNotification *)notification
{
    BOOL initial = !_appearanceKnown;
    BOOL dark = _dark, opaque = _opaqueGlass, reduced = _reducedMotion;
    [self syncAppearance];
    if (!initial && dark == _dark && opaque == _opaqueGlass && reduced == _reducedMotion) {
        return;
    }
    if (_hasFrame) {
        [self showFrame:_frame transition:NO];
    }
    if (self.motion != NULL) {
        self.motion(_reducedMotion);
    }
}

- (void)observeValueForKeyPath:(NSString *)key
                      ofObject:(id)object
                        change:(NSDictionary *)change
                       context:(void *)context
{
    if (object == self.item.button && [key isEqualToString:@"effectiveAppearance"]) {
        // AppKit can emit this KVO notification on every display refresh.
        // Accessibility changes also arrive independently via NSWorkspace.
        if (_appearance != self.item.button.effectiveAppearance) {
            [self motionChanged:nil];
        }
    } else {
        [super observeValueForKeyPath:key ofObject:object change:change context:context];
    }
}

- (void)reportHover:(BOOL)inside
{
    if (self.hover != NULL && self.pointerInside != inside) {
        self.pointerInside = inside;
        self.hover(inside);
    }
}

- (void)mouseEntered:(__unused NSEvent *)event
{
    [self reportHover:YES];
}

- (void)mouseExited:(__unused NSEvent *)event
{
    [self reportHover:NO];
}

- (void)configureClicks:(NSStatusBarButton *)button
{
    button.target = self;
    button.action = @selector(pressed:);
    [button sendActionOn:NSEventMaskLeftMouseUp | NSEventMaskRightMouseUp];
}

- (void)pressed:(NSStatusBarButton *)button
{
    [self pressed:button event:NSApp.currentEvent];
}

- (void)pressed:(NSStatusBarButton *)button event:(NSEvent *)event
{
    [self.feedbackTimer invalidate];
    [self.feedback orderOut:nil];
    self.feedback = nil;
    // AppKit sends one action on release. Option can be released before the
    // mouse button. Only consult the cell's saved press for this left click.
    NSEventModifierFlags modifiers = event.modifierFlags;
    if (event.type == NSEventTypeLeftMouseUp) {
        modifiers |= button.cell.mouseDownFlags;
    }
    BOOL modified = (event.type == NSEventTypeLeftMouseUp || event.type == NSEventTypeLeftMouseDown) &&
        (modifiers & (NSEventModifierFlagOption | NSEventModifierFlagControl)) != 0;
    if ((modified || event.type == NSEventTypeRightMouseUp) && self.quickClick != NULL && self.quickClick()) {
        return;
    }

    // At action time, AppKit places the button window on the screen that received the click.
    if (self.click == NULL) {
        return;
    }
    int32_t x = 0, y = 0, width = 0, height = 0;
    BOOL pointer = event.type == NSEventTypeLeftMouseUp || event.type == NSEventTypeRightMouseUp ||
                   event.type == NSEventTypeLeftMouseDown;
    if (!ReadButtonBounds(button, &x, &y, &width, &height) && pointer) {
        // The global mouse-up belongs to the clicked display even if the status
        // window is still at the origin and the pointer has since moved away.
        CGEventRef click = event.CGEvent;
        NSPoint point = click ? CGEventGetUnflippedLocation(click) :
            (event.window ? [event.window convertPointToScreen:event.locationInWindow] : event.locationInWindow);
        NSArray<NSScreen *> *screens = NSScreen.screens;
        for (NSScreen *screen in screens) {
            NSRect rect = MenuBarClickRect(point, screen.frame, NSStatusBar.systemStatusBar.thickness);
            if (!NSIsEmptyRect(rect)) {
                WriteMenuAnchor(rect, NSMaxY(screens.firstObject.frame), &x, &y, &width, &height);
                break;
            }
        }
    }

    if (width > 0 && self.item.statusBar != nil) {
        if (@available(macOS 14.0, *)) {
            [NSApp activate];
        } else {
            [NSApp activateIgnoringOtherApps:YES];
        }
    }
    if (self.click != NULL) {
        self.click(x, y, width, height);
    }
}

@end

void amp_feedback(void)
{
    @autoreleasepool {
        if (NSThread.isMainThread && NSApp != nil) {
            [NSHapticFeedbackManager.defaultPerformer performFeedbackPattern:NSHapticFeedbackPatternGeneric
                                                             performanceTime:NSHapticFeedbackPerformanceTimeNow];
        }
    }
}

void *amphetamine_status_item_create_fold_v11(StatusItemClick click, StatusItemHover hover, StatusItemMotion motion,
                                               StatusItemQuickClick quickClick)
{
    @autoreleasepool {
        if (![NSThread isMainThread] || NSApp == nil || click == NULL || hover == NULL) {
            return NULL;
        }

        NSStatusBar *bar = NSStatusBar.systemStatusBar;
        NSStatusItem *item = [bar statusItemWithLength:StatusItemWidth];
        NSStatusBarButton *button = item.button;
        if (button == nil) {
            if (item != nil) {
                [bar removeStatusItem:item];
            }
            return NULL;
        }

        AmphetamineStatusItem *host = [AmphetamineStatusItem new];
        host.item = item;
        host.click = click;
        host.quickClick = quickClick;
        host.hover = hover;
        host.motion = motion;
        [NSWorkspace.sharedWorkspace.notificationCenter
            addObserver:host
               selector:@selector(motionChanged:)
                   name:NSWorkspaceAccessibilityDisplayOptionsDidChangeNotification
                 object:nil];
        [host motionChanged:nil];
        button.title = @"";
        button.imagePosition = NSImageOnly;
        button.imageScaling = NSImageScaleNone;
        button.wantsLayer = YES;
        [host configureClicks:button];

        // AppKit tracks the visible rectangle even when the menu bar moves to a different display.
        NSTrackingAreaOptions options =
            NSTrackingMouseEnteredAndExited | NSTrackingActiveAlways | NSTrackingInVisibleRect;
        host.trackingArea = [[NSTrackingArea alloc] initWithRect:NSZeroRect
                                                         options:options
                                                           owner:host
                                                        userInfo:nil];
        [button addTrackingArea:host.trackingArea];
        button.postsFrameChangedNotifications = YES;
        [NSNotificationCenter.defaultCenter addObserver:host
                                               selector:@selector(buttonResized:)
                                                   name:NSViewFrameDidChangeNotification
                                                 object:button];
        [button addObserver:host forKeyPath:@"effectiveAppearance" options:0 context:NULL];
        return (__bridge_retained void *)host;
    }
}

// Keep the previous entry points usable by an older managed host. A new
// host checks for v12 at creation, before sending any extended frames.
void *amphetamine_status_item_create_fold_v12(StatusItemClick click, StatusItemHover hover, StatusItemMotion motion,
                                              StatusItemQuickClick quickClick)
{
    return amphetamine_status_item_create_fold_v11(click, hover, motion, quickClick);
}

void amphetamine_status_item_show_fold_v2(void *handle, int32_t state, int32_t theme, int32_t options, int32_t level,
                                          int32_t compact, int32_t hover, int32_t scene, int32_t lidPose,
                                          int32_t lightPose, int32_t transition, int32_t mainsPose,
                                          int32_t fromState, int32_t blendStep)
{
    if (!handle || (uint32_t)state > Restore || (uint32_t)theme >= ThemeCount || (uint32_t)options > 15 ||
        (uint32_t)level > ProgressSteps || (uint32_t)compact > 1 || (uint32_t)hover > FrameLift ||
        (uint32_t)scene >= SceneFrames || lidPose < -1 || lidPose > PoseSteps || lightPose < -1 ||
        lightPose > PoseSteps || mainsPose < -1 || mainsPose > PoseSteps || (uint32_t)fromState > Restore ||
        blendStep < -1 || blendStep > PoseSteps) {
        return;
    }

    @autoreleasepool {
        AmphetamineStatusItem *host = (__bridge AmphetamineStatusItem *)handle;
        [host showFrame:(FoldFrame){state, theme, options, level, compact, hover, scene, lidPose, lightPose,
                                    mainsPose, fromState, blendStep}
              transition:transition != 0];
    }
}

void amphetamine_status_item_show_fold(void *handle, int32_t state, int32_t theme, int32_t options, int32_t level,
                                       int32_t compact, int32_t hover, int32_t scene, int32_t lidPose,
                                       int32_t lightPose, int32_t transition)
{
    amphetamine_status_item_show_fold_v2(handle, state, theme, options, level, compact, hover, scene, lidPose,
                                         lightPose, transition, -1, 0, -1);
}

// Borrowed on the UI thread until the next frame. Copy the full landscape,
// including the areas on either side of the laptop.
const uint8_t *amphetamine_status_item_preview_v2(void *handle, int32_t theme, int32_t *width, int32_t *stride)
{
    AmphetamineStatusItem *host = (__bridge AmphetamineStatusItem *)handle;
    NSBitmapImageRep *bitmap = theme == -1 ? host.preview : [host swatchForTheme:theme];
    if (!bitmap.bitmapData || bitmap.pixelsHigh != 40 || bitmap.bitsPerPixel != 32 || bitmap.bitmapFormat != 0 ||
        (bitmap.pixelsWide != CompactArtWidth * 2 && bitmap.pixelsWide != WideArtWidth * 2)) {
        return NULL;
    }
    *width = (int32_t)bitmap.pixelsWide;
    *stride = (int32_t)bitmap.bytesPerRow;
    return bitmap.bitmapData;
}

// Use the system UI face with tabular digits and its own colon spacing.
// Only the trailing advance absorbs the unused width, never the gaps between digits.
static NSAttributedString *StatusTimerTitle(NSString *text)
{
    const CGFloat slot = 37.75;
    CGFloat size = text.length <= 5 ? 13 : text.length == 7 ? 12.25 : text.length == 8 ? 11 : 10;
    NSFont *font = [NSFont monospacedDigitSystemFontOfSize:size weight:NSFontWeightMedium];
    if (text.length > 5) {
        NSDictionary *traits = @{NSFontWidthTrait : @(NSFontWidthCondensed), NSFontWeightTrait : @(NSFontWeightMedium)};
        NSFontDescriptor *narrow = [font.fontDescriptor fontDescriptorByAddingAttributes:@{NSFontTraitsAttribute : traits}];
        font = [NSFont fontWithDescriptor:narrow size:size] ?: font;
    }
    CGFloat width = [text sizeWithAttributes:@{NSFontAttributeName : font}].width;
    // Some older system fonts lack a condensed face. Fit long durations without truncating them.
    if (width > slot) {
        font = [NSFont fontWithDescriptor:font.fontDescriptor size:size * (slot - .55) / width] ?: font;
    }
    NSMutableAttributedString *title = [[NSMutableAttributedString alloc] initWithString:text
                                                                            attributes:@{NSFontAttributeName : font}];
    [title addAttribute:NSKernAttributeName value:@(slot - title.size.width) range:NSMakeRange(text.length - 1, 1)];
    return title;
}

void amphetamine_status_item_set_text(void *handle, const char *tooltip, const char *timer,
                                      int32_t showTimer, int32_t animate)
{
    @autoreleasepool {
        AmphetamineStatusItem *host = (__bridge AmphetamineStatusItem *)handle;
        NSStatusBarButton *button = host.item.button;
        if (tooltip != NULL) {
            NSString *text = [NSString stringWithUTF8String:tooltip];
            button.toolTip = text;
            [button setAccessibilityLabel:text];
        }
        // The artwork reclaims the space of hidden digits within the same button.
        if (timer != NULL) {
            NSString *text = [NSString stringWithUTF8String:timer];
            NSCellImagePosition position = showTimer && text.length ? NSImageLeft : NSImageOnly;
            if (position == NSImageLeft) {
                // Change format gently at the hour boundary, never on every tick.
                if (animate && button.title.length && button.title.length != text.length &&
                    (button.title.length > 5 || text.length > 5) &&
                    !NSWorkspace.sharedWorkspace.accessibilityDisplayShouldReduceMotion) {
                    FadeButton(button, .16);
                }
                button.attributedTitle = StatusTimerTitle(text);
            } else {
                button.title = @"";
            }
            if (button.imagePosition != position) {
                button.imagePosition = position;
            }
        }
        [host placeArtwork];
        [host placeGlass];
    }
}

static NSRect ShortcutFeedbackFrame(NSRect anchor, NSRect screen, CGFloat width, CGFloat height)
{
    CGFloat x = MAX(NSMinX(screen) + 6, MIN(NSMidX(anchor) - width / 2, NSMaxX(screen) - width - 6));
    return NSMakeRect(round(x), round(NSMinY(anchor) - height - 6), width, height);
}

// Keyboard feedback lives below the status item, without changing its width or taking focus.
static NSPanel *ShortcutFeedbackPanel(NSString *text, NSRect anchor, NSRect screen)
{
    NSTextField *label = [NSTextField labelWithString:text];
    label.font = [NSFont systemFontOfSize:13 weight:NSFontWeightMedium];
    [label sizeToFit];
    CGFloat width = ceil(NSWidth(label.frame)) + 28;
    CGFloat height = ceil(NSHeight(label.frame)) + 16;
    NSRect frame = ShortcutFeedbackFrame(anchor, screen, width, height);
    NSPanel *panel = [[NSPanel alloc] initWithContentRect:frame
        styleMask:NSWindowStyleMaskBorderless | NSWindowStyleMaskNonactivatingPanel
        backing:NSBackingStoreBuffered defer:NO];
    panel.opaque = NO;
    panel.backgroundColor = NSColor.clearColor;
    panel.hasShadow = YES;
    panel.hidesOnDeactivate = NO;
    panel.ignoresMouseEvents = YES;
    panel.level = NSStatusWindowLevel;
    panel.collectionBehavior = NSWindowCollectionBehaviorTransient | NSWindowCollectionBehaviorCanJoinAllSpaces |
        NSWindowCollectionBehaviorFullScreenAuxiliary;
    NSVisualEffectView *surface = [[NSVisualEffectView alloc] initWithFrame:NSMakeRect(0, 0, width, height)];
    surface.material = NSVisualEffectMaterialPopover;
    surface.state = NSVisualEffectStateActive;
    surface.wantsLayer = YES;
    surface.layer.cornerRadius = 11;
    surface.layer.masksToBounds = YES;
    [label setFrameOrigin:NSMakePoint(14, 8)];
    [surface addSubview:label];
    panel.contentView = surface;
    return panel;
}

void amphetamine_status_item_shortcut_feedback(void *handle, const char *message, int32_t animate)
{
    @autoreleasepool {
        AmphetamineStatusItem *host = (__bridge AmphetamineStatusItem *)handle;
        NSStatusBarButton *button = host.item.button;
        NSWindow *window = button.window;
        NSRect screen = window.screen.frame;
        NSRect anchor = [window convertRectToScreen:[button convertRect:button.bounds toView:nil]];
        if (!IsMenuBarRect(anchor, screen, NSStatusBar.systemStatusBar.thickness)) {
            return;
        }
        [host.feedbackTimer invalidate];
        [host.feedback orderOut:nil];
        NSPanel *panel = ShortcutFeedbackPanel([NSString stringWithUTF8String:message], anchor, screen);
        host.feedback = panel;
        BOOL fade = animate && !NSWorkspace.sharedWorkspace.accessibilityDisplayShouldReduceMotion;
        panel.alphaValue = fade ? 0 : 1;
        [panel orderFrontRegardless];
        if (fade) {
            [NSAnimationContext runAnimationGroup:^(NSAnimationContext *context) {
                context.duration = .12;
                panel.animator.alphaValue = 1;
            } completionHandler:nil];
        }
        __weak AmphetamineStatusItem *owner = host;
        host.feedbackTimer = [NSTimer scheduledTimerWithTimeInterval:1.6 repeats:NO block:^(__unused NSTimer *timer) {
            [NSAnimationContext runAnimationGroup:^(NSAnimationContext *context) {
                context.duration = fade ? .16 : 0;
                panel.animator.alphaValue = 0;
            } completionHandler:^{
                [panel orderOut:nil];
                if (owner.feedback == panel) {
                    owner.feedback = nil;
                    owner.feedbackTimer = nil;
                }
            }];
        }];
    }
}

int32_t amphetamine_status_item_get_bounds(void *handle, int32_t *x, int32_t *y, int32_t *width, int32_t *height)
{
    @autoreleasepool {
        AmphetamineStatusItem *host = (__bridge AmphetamineStatusItem *)handle;
        return ReadButtonBounds(host.item.button, x, y, width, height);
    }
}

void amphetamine_status_item_destroy(void *handle)
{
    @autoreleasepool {
        AmphetamineStatusItem *host = (__bridge_transfer AmphetamineStatusItem *)handle;
        [host.feedbackTimer invalidate];
        [host.feedback orderOut:nil];
        host.click = NULL;
        host.quickClick = NULL;
        host.hover = NULL;
        [NSWorkspace.sharedWorkspace.notificationCenter removeObserver:host];
        host.motion = NULL;
        NSStatusBarButton *button = host.item.button;
        [NSNotificationCenter.defaultCenter removeObserver:host];
        [button removeObserver:host forKeyPath:@"effectiveAppearance"];
        [button removeTrackingArea:host.trackingArea];
        [host removeArtwork];
        [host removeGlass];
        button.target = nil;
        button.action = NULL;
        button.image = nil;
        [NSStatusBar.systemStatusBar removeStatusItem:host.item];
    }
}
