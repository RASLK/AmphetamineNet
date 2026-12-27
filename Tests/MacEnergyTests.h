#if HAS_GLASS_SDK
@interface EnergyStatusButton : NSStatusBarButton
@property(nonatomic) int glassPlacements;
@end

@implementation EnergyStatusButton
- (NSRect)convertRect:(NSRect)rect toView:(NSView *)view
{
    if (view && view == self.superview) {
        self.glassPlacements++;
    }
    return [super convertRect:rect toView:view];
}
@end

@interface EnergyStatusHost : AmphetamineStatusItem
@end

@implementation EnergyStatusHost
- (Look)lookForFrame:(FoldFrame)frame
{
    Look look = [super lookForFrame:frame];
    look.opaqueGlass = NO;
    return look;
}
@end

static void VerifyGlassPlacement(StatusGlassBacking *glass, EnergyStatusButton *button)
{
    NSRect image = [button.cell imageRectForBounds:button.bounds];
    Require(glass.superview == button.superview &&
            NSEqualRects(glass.frame, [button convertRect:image toView:button.superview]),
            @"", "glass no longer follows the image slot");
}
#endif

static void VerifyMacEnergy(void)
{
#if HAS_GLASS_SDK
    if (@available(macOS 26.0, *)) {
        NSRect bounds = NSMakeRect(0, 0, StatusItemWidth + 30, 42);
        NSWindow *window = [[NSWindow alloc] initWithContentRect:bounds styleMask:NSWindowStyleMaskBorderless
                                                       backing:NSBackingStoreBuffered defer:NO];
        NSView *firstBar = [[NSView alloc] initWithFrame:bounds];
        NSView *secondBar = [[NSView alloc] initWithFrame:bounds];
        [window.contentView addSubview:firstBar];
        [window.contentView addSubview:secondBar];
        EnergyStatusButton *button = [[EnergyStatusButton alloc] initWithFrame:NSMakeRect(8, 6, StatusItemWidth, 24)];
        button.imageScaling = NSImageScaleNone;
        button.imagePosition = NSImageOnly;
        button.title = @"";
        button.wantsLayer = YES;
        button.postsFrameChangedNotifications = YES;
        [firstBar addSubview:button];
        TestStatusItem *item = [TestStatusItem new];
        item.fixtureButton = button;
        EnergyStatusHost *host = [EnergyStatusHost new];
        host.item = item;
        [NSNotificationCenter.defaultCenter addObserver:host selector:@selector(buttonResized:)
                                                   name:NSViewFrameDidChangeNotification object:button];
        void *handle = (__bridge void *)host;
        amphetamine_status_item_show_fold(handle, Timed, Glass, 1, 10, 0, 0, 0, -1, -1, 0);
        StatusGlassBacking *glass = (StatusGlassBacking *)firstBar.subviews.firstObject;
        Require([glass isKindOfClass:StatusGlassBacking.class], @"", "glass backing missing");
        VerifyGlassPlacement(glass, button);
        StatusArtworkView *art = (StatusArtworkView *)button.subviews.firstObject;
        id firstPixels = art.layer.contents;
        int placements = button.glassPlacements;
        for (int scene = 1; scene < SceneFrames; ++scene) {
            [CATransaction begin];
            amphetamine_status_item_show_fold(handle, Timed, Glass, 1, 10, 0, 0, scene, -1, -1, 0);
            [CATransaction commit];
            Require(![art.layer animationForKey:@"contents"], @"", "weather tick acquired an implicit fade");
        }
        Require(art.layer.contents != firstPixels && button.glassPlacements == placements, @"",
                "stable animation either redid button layout or kept stale artwork");

        NSRect openFace = glass.material.frame;
        NSInteger restTint = glass.tintKey;
        amphetamine_status_item_show_fold(handle, Timed, Glass, 1, 10, 0, 3, 0, PoseSteps / 2, -1, 0);
        Require(!NSEqualRects(glass.material.frame, openFace) && glass.tintKey != restTint &&
                button.glassPlacements == placements, @"", "hover or lid transition left glass stale");

        button.frameOrigin = NSMakePoint(13, 9);
        VerifyGlassPlacement(glass, button);
        amphetamine_status_item_set_text(handle, NULL, "59:59", 1, 0);
        VerifyGlassPlacement(glass, button);
        amphetamine_status_item_show_fold(handle, Timed, Glass, 1, 10, 1, 3, 0, -1, -1, 0);
        VerifyGlassPlacement(glass, button);
        Require(NSWidth(glass.frame) == CompactArtWidth, @"", "backing missed the compact image slot");

        [button removeFromSuperview];
        [secondBar addSubview:button];
        amphetamine_status_item_show_fold(handle, Timed, Glass, 1, 10, 1, FrameLift, 1, -1, -1, 0);
        VerifyGlassPlacement(glass, button);
        [NSNotificationCenter.defaultCenter removeObserver:host];
    }
#endif
}
