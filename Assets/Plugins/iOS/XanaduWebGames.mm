#import <UIKit/UIKit.h>
#import <WebKit/WebKit.h>
#import <AVFoundation/AVFoundation.h>
#import <fcntl.h>
#import <unistd.h>
#include <math.h>
#include <stdint.h>
#import "XanaduWebAssetServer.h"

extern "C" UIViewController *UnityGetGLViewController(void);
extern "C" void UnityPause(int pause);
extern "C" int UnityIsPaused(void);
extern "C" int UnityShouldAutorotate(void);
extern "C" int UnityRequestedScreenOrientation(void);
extern "C" int XanaduAudio_PrepareSession(void);

@class XanaduWebGameController;
static XanaduWebGameController *CurrentGame;
static BOOL Running;
static NSString *LastError;
static NSString *BombItPendingJSON;
static NSString *const MojiangProjectURL = @"https://github.com/huacnlee/mahjong";
static NSString *const MojiangLinkHandler = @"mojiangExternalLink";

static WKContentWorld *MojiangLinkWorld(void)
{
    return [WKContentWorld worldWithName:@"xanadu.mojiang.external-navigation"];
}

@interface XanaduMojiangWebView : WKWebView
@property(nonatomic, copy) BOOL (^escape)(void);
@end

@implementation XanaduMojiangWebView
- (BOOL)accessibilityPerformEscape { return self.escape ? self.escape() : [super accessibilityPerformEscape]; }
@end

@interface XanaduWebCardOverlay : UIView
@property(nonatomic, copy) BOOL (^escape)(void);
@end

@implementation XanaduWebCardOverlay
- (BOOL)accessibilityPerformEscape { return self.escape ? self.escape() : [super accessibilityPerformEscape]; }
@end

static NSString *JSONString(id value)
{
    NSData *data = [NSJSONSerialization dataWithJSONObject:value options:NSJSONWritingFragmentsAllowed error:nil];
    return data ? [[NSString alloc] initWithData:data encoding:NSUTF8StringEncoding] : @"null";
}

// One global feedback journal orders edits from either paused-Unity web game.
// ACK stays as a tombstone so an old Bomb It file cannot reappear after migration.
static BOOL WebFeedbackBoolean(id value)
{
    return value && CFGetTypeID((__bridge CFTypeRef)value) == CFBooleanGetTypeID();
}
static NSString *WebFeedbackPath(BOOL legacy)
{
    NSURL *support = [NSFileManager.defaultManager URLsForDirectory:NSApplicationSupportDirectory inDomains:NSUserDomainMask].firstObject;
    return [[support URLByAppendingPathComponent:legacy ? @"XanaduWebGames/bomb-it/feedback-pending-v1.json" : @"XanaduWebGames/feedback/journal-v2.json"] path];
}
static NSDictionary *WebFeedbackReadRecord(void)
{
    NSString *path = WebFeedbackPath(NO);
    BOOL legacy = ![NSFileManager.defaultManager fileExistsAtPath:path];
    if (legacy) path = WebFeedbackPath(YES);
    NSData *bytes = [NSData dataWithContentsOfFile:path];
    if (!bytes || bytes.length > 1024) return nil;
    id value = [NSJSONSerialization JSONObjectWithData:bytes options:0 error:nil];
    if (![value isKindOfClass:NSDictionary.class]) return nil;
    id schema = value[@"schemaVersion"], revision = value[@"revision"];
    if (![schema isKindOfClass:NSNumber.class] || WebFeedbackBoolean(schema) || [schema doubleValue] != (legacy ? 1 : 2)
        || ![revision isKindOfClass:NSString.class] || ![[NSUUID alloc] initWithUUIDString:revision]
        || !WebFeedbackBoolean(value[@"soundEnabled"]) || !WebFeedbackBoolean(value[@"hapticsEnabled"])
        || (!legacy && !WebFeedbackBoolean(value[@"pending"]))) return nil;
    if (legacy) {
        NSMutableDictionary *record = [value mutableCopy];
        record[@"schemaVersion"] = @2; record[@"pending"] = @YES; record[@"source"] = @"bomb-it"; return record;
    }
    return value;
}
static NSDictionary *WebFeedbackReadPending(void)
{
    NSDictionary *record = WebFeedbackReadRecord();
    if (!record || ![record[@"pending"] boolValue]) return nil;
    return @{ @"schemaVersion":@1, @"revision":record[@"revision"], @"soundEnabled":record[@"soundEnabled"], @"hapticsEnabled":record[@"hapticsEnabled"] };
}
static BOOL WebFeedbackWriteRecord(NSDictionary *record)
{
    NSData *bytes = [NSJSONSerialization dataWithJSONObject:record options:0 error:nil];
    NSString *path = WebFeedbackPath(NO), *directory = path.stringByDeletingLastPathComponent;
    if (!bytes || ![NSFileManager.defaultManager createDirectoryAtPath:directory withIntermediateDirectories:YES attributes:nil error:nil]) return NO;
    NSString *temporary = [directory stringByAppendingPathComponent:[@".feedback-" stringByAppendingString:NSUUID.UUID.UUIDString]];
    int file = open(temporary.fileSystemRepresentation, O_WRONLY | O_CREAT | O_EXCL, 0600);
    if (file < 0) return NO;
    NSUInteger written = 0;
    while (written < bytes.length) {
        ssize_t count = write(file, ((const char *)bytes.bytes) + written, bytes.length - written);
        if (count < 0 && errno == EINTR) continue;
        if (count <= 0) break;
        written += (NSUInteger)count;
    }
    BOOL okay = written == bytes.length && fsync(file) == 0;
    if (close(file) != 0) okay = NO;
    if (okay) okay = rename(temporary.fileSystemRepresentation, path.fileSystemRepresentation) == 0;
    if (!okay) unlink(temporary.fileSystemRepresentation);
    if (okay) {
        int directoryFD = open(directory.fileSystemRepresentation, O_RDONLY);
        okay = directoryFD >= 0 && fsync(directoryFD) == 0;
        if (directoryFD >= 0) close(directoryFD);
    }
    return okay;
}
static BOOL WebFeedbackWritePending(NSString *source, BOOL sound, BOOL haptics)
{
    if (![source isEqual:@"bomb-it"] && ![source isEqual:@"level-devil"]) return NO;
    return WebFeedbackWriteRecord(@{ @"schemaVersion":@2, @"revision":NSUUID.UUID.UUIDString, @"source":source,
        @"pending":@YES, @"soundEnabled":@(sound), @"hapticsEnabled":@(haptics) });
}
static BOOL WebFeedbackAcknowledge(NSString *revision)
{
    NSDictionary *record = WebFeedbackReadRecord();
    if (!revision.length) return NO;
    if (!record) return ![NSFileManager.defaultManager fileExistsAtPath:WebFeedbackPath(NO)] && ![NSFileManager.defaultManager fileExistsAtPath:WebFeedbackPath(YES)];
    if (![record[@"revision"] isEqual:revision]) return NO;
    NSMutableDictionary *acknowledged = [record mutableCopy]; acknowledged[@"pending"] = @NO;
    return WebFeedbackWriteRecord(acknowledged);
}

// Cut the Rope's existing synchronous API must acknowledge the completed write,
// not an enqueued WKScriptMessage. Only that game's exact serialized strings live here.
static NSDictionary *CutSave(NSDictionary *request)
{
    NSString *operation = request[@"operation"], *key = request[@"key"], *value = request[@"value"];
    if (![operation isKindOfClass:NSString.class] || ![key isKindOfClass:NSString.class] || !key.length || key.length > 128)
        return @{ @"ok":@NO, @"error":@"Invalid save operation or key" };
    NSURL *support = [NSFileManager.defaultManager URLsForDirectory:NSApplicationSupportDirectory inDomains:NSUserDomainMask].firstObject;
    NSString *directory = [[support URLByAppendingPathComponent:@"XanaduWebGames/cut-the-rope" isDirectory:YES] path];
    NSError *error = nil;
    if (![NSFileManager.defaultManager createDirectoryAtPath:directory withIntermediateDirectories:YES attributes:nil error:&error])
        return @{ @"ok":@NO, @"error":error.localizedDescription ?: @"Cannot open save directory" };
    NSString *name = [[[key dataUsingEncoding:NSUTF8StringEncoding] base64EncodedStringWithOptions:0] stringByReplacingOccurrencesOfString:@"/" withString:@"_"];
    NSString *path = [directory stringByAppendingPathComponent:name];
    if ([operation isEqual:@"read"]) {
        if (![NSFileManager.defaultManager fileExistsAtPath:path]) return @{ @"ok":@YES, @"value":NSNull.null };
        NSString *saved = [NSString stringWithContentsOfFile:path encoding:NSUTF8StringEncoding error:&error];
        return saved ? @{ @"ok":@YES, @"value":saved } : @{ @"ok":@NO, @"error":error.localizedDescription ?: @"Cannot read save" };
    }
    BOOL success = NO;
    if ([operation isEqual:@"write"] && [value isKindOfClass:NSString.class] && value.length <= 1048576) {
        NSData *bytes = [value dataUsingEncoding:NSUTF8StringEncoding];
        NSString *temporary = [directory stringByAppendingPathComponent:[@".pending-" stringByAppendingString:NSUUID.UUID.UUIDString]];
        int file = open(temporary.fileSystemRepresentation, O_WRONLY | O_CREAT | O_EXCL, 0600);
        if (file >= 0) {
            NSUInteger written = 0;
            while (written < bytes.length) {
                ssize_t count = write(file, ((const char *)bytes.bytes) + written, bytes.length - written);
                if (count < 0 && errno == EINTR) continue;
                if (count <= 0) break;
                written += (NSUInteger)count;
            }
            success = written == bytes.length && fsync(file) == 0;
            if (close(file) != 0) success = NO;
            if (success) success = rename(temporary.fileSystemRepresentation, path.fileSystemRepresentation) == 0;
            if (!success) unlink(temporary.fileSystemRepresentation);
        }
    } else if ([operation isEqual:@"remove"]) {
        success = unlink(path.fileSystemRepresentation) == 0 || errno == ENOENT;
    }
    if (success) {
        int directoryFD = open(directory.fileSystemRepresentation, O_RDONLY);
        success = directoryFD >= 0 && fsync(directoryFD) == 0;
        if (directoryFD >= 0) close(directoryFD);
    }
    return success ? @{ @"ok":@YES } : @{ @"ok":@NO, @"error":@"Save did not complete; existing data was retained where possible" };
}

@interface XanaduWebGameController : UIViewController <WKNavigationDelegate, WKUIDelegate, WKScriptMessageHandler>
@property(nonatomic, copy) NSString *game;
@property(nonatomic, strong) XanaduWebAssetServer *server;
@property(nonatomic, strong) WKWebView *web;
@property(nonatomic, strong) WKNavigation *navigation;
@property(nonatomic, copy) NSString *bridgeSource;
@property(nonatomic, strong) UILabel *loading;
@property(nonatomic, strong) UIButton *closeButton;
@property(nonatomic, strong) NSTimer *timer;
@property(nonatomic, strong) UIView *failurePanel;
@property(nonatomic, strong) XanaduWebCardOverlay *mojiangExitConfirmation;
@property(nonatomic, strong) UIButton *failureDetails;
@property(nonatomic, copy) NSString *pendingFailure;
@property(nonatomic, copy) NSString *exitRequest;
@property(nonatomic) BOOL sound;
@property(nonatomic) BOOL webHaptics;
@property(nonatomic, copy) NSString *webFeedbackToken;
@property(nonatomic, copy) NSString *webLastFeedbackRequest;
@property(nonatomic, copy) NSDictionary *webLastFeedbackResult;
@property(nonatomic) NSInteger webLastHapticPress;
@property(nonatomic) double webLastHapticTime;
@property(nonatomic) BOOL active;
@property(nonatomic) BOOL interrupted;
@property(nonatomic) BOOL configured;
@property(nonatomic) BOOL ready;
@property(nonatomic) BOOL finished;
@property(nonatomic) BOOL fault;
@property(nonatomic) BOOL cutWriteFailed;
@property(nonatomic) BOOL cutRetryPending;
@property(nonatomic) BOOL ownsUnityPause;
@property(nonatomic) BOOL previousIdleTimerDisabled;
@property(nonatomic) BOOL polling;
@property(nonatomic) BOOL mediaPlaybackSuspended;
@property(nonatomic, copy) NSString *mojiangBackRequest;
@property(nonatomic) CGRect viewportBounds;
@property(nonatomic) UIEdgeInsets viewportInsets;
@property(nonatomic) NSInteger generation;
@property(nonatomic) NSInteger lifecycleRevision;
@property(nonatomic) double lastTick;
@property(nonatomic) double loadingElapsed;
@property(nonatomic) double exitElapsed;
@property(nonatomic) double statusElapsed;
- (void)open;
- (void)finish:(NSString *)error;
- (void)requestClose;
@end

@implementation XanaduWebGameController
- (BOOL)isZhaoyun { return [self.game isEqual:@"zhaoyun-adou"]; }
- (BOOL)isCut { return [self.game isEqual:@"cut-the-rope"]; }
- (BOOL)isBombIt { return [self.game isEqual:@"bomb-it"]; }
- (BOOL)isLevelDevil { return [self.game isEqual:@"level-devil"]; }
- (BOOL)isMojiang { return [self.game isEqual:@"mojiang"]; }
- (BOOL)hasFeedbackSettings { return self.isBombIt || self.isLevelDevil; }
- (NSString *)eventHostObject { return self.isBombIt ? @"BombItHost" : @"LevelDevilHost"; }
- (UIInterfaceOrientationMask)supportedInterfaceOrientations
{
    if (self.isZhaoyun) return UIInterfaceOrientationMaskPortrait;
    // Unity ScreenOrientation.LandscapeLeft maps to UIKit LandscapeRight.
    return self.isCut ? UIInterfaceOrientationMaskAllButUpsideDown : UIInterfaceOrientationMaskLandscapeRight;
}
- (UIInterfaceOrientation)preferredInterfaceOrientationForPresentation
{
    return self.isZhaoyun || self.isCut ? UIInterfaceOrientationPortrait : UIInterfaceOrientationLandscapeRight;
}
- (BOOL)shouldAutorotate { return YES; }
- (BOOL)prefersStatusBarHidden { return YES; }
- (BOOL)prefersHomeIndicatorAutoHidden { return YES; }
- (void)open
{
    self.modalPresentationStyle = UIModalPresentationFullScreen;
    self.modalInPresentation = YES;
    self.active = UIApplication.sharedApplication.applicationState == UIApplicationStateActive;
    self.previousIdleTimerDisabled = UIApplication.sharedApplication.idleTimerDisabled;
    UIApplication.sharedApplication.idleTimerDisabled = YES;
    NSNotificationCenter *center = NSNotificationCenter.defaultCenter;
    [center addObserver:self selector:@selector(resigned:) name:UIApplicationWillResignActiveNotification object:nil];
    [center addObserver:self selector:@selector(activated:) name:UIApplicationDidBecomeActiveNotification object:nil];
    [center addObserver:self selector:@selector(audioInterrupted:) name:AVAudioSessionInterruptionNotification object:nil];
    [self presentWhenOrientationReady:0];
}
- (void)presentWhenOrientationReady:(NSInteger)attempt
{
    if (self.finished) return;
    UIViewController *presenter = UnityGetGLViewController();
    if (!presenter || presenter.presentedViewController) { [self finish:@"另一个系统页面尚未关闭，请稍后重试。"]; return; }
    // Screen.orientation is applied on a later Unity frame. UIKit rejects a
    // fullscreen controller if its orientation and the app's current mask clash.
    UIInterfaceOrientationMask required = (UIInterfaceOrientationMask)(1 << self.preferredInterfaceOrientationForPresentation);
    UIApplication *application = UIApplication.sharedApplication;
    UIInterfaceOrientationMask rootMask = presenter.supportedInterfaceOrientations;
    // Calling UIApplication directly reads the plist defaults, bypassing Unity's
    // delegate implementation that owns its dynamically requested orientation.
    id<UIApplicationDelegate> delegate = application.delegate;
    UIInterfaceOrientationMask appMask = [delegate respondsToSelector:@selector(application:supportedInterfaceOrientationsForWindow:)]
        ? [delegate application:application supportedInterfaceOrientationsForWindow:presenter.view.window]
        : [application supportedInterfaceOrientationsForWindow:presenter.view.window];
    UIInterfaceOrientationMask allowed = appMask & rootMask;
    if (attempt == 0 || attempt % 60 == 0)
        NSLog(@"[XanaduWebGames] %s orientation attempt=%ld required=%lu app=%lu root=%lu scene=%ld active=%d transition=%d",
            self.game.UTF8String, (long)attempt, (unsigned long)required, (unsigned long)appMask,
            (unsigned long)rootMask, (long)presenter.view.window.windowScene.interfaceOrientation,
            self.active, presenter.transitionCoordinator != nil);
    if (!self.active || !(allowed & required) || presenter.transitionCoordinator) {
        if (attempt >= 300) { [self finish:@"屏幕方向尚未切换完成，请重新进入游戏。"]; return; }
        dispatch_after(dispatch_time(DISPATCH_TIME_NOW, NSEC_PER_SEC / 60), dispatch_get_main_queue(), ^{ [self presentWhenOrientationReady:attempt + 1]; });
        return;
    }
    NSLog(@"[XanaduWebGames] %s presenting required=%lu allowed=%lu", self.game.UTF8String, (unsigned long)required, (unsigned long)allowed);
    [presenter presentViewController:self animated:NO completion:nil];
}
- (void)viewDidLoad
{
    [super viewDidLoad];
    self.view.backgroundColor = UIColor.blackColor;
    self.closeButton = [UIButton buttonWithType:UIButtonTypeSystem]; self.closeButton.translatesAutoresizingMaskIntoConstraints = NO;
    [self.closeButton setTitle:@"‹ 返回大厅" forState:UIControlStateNormal];
    [self.closeButton setTitleColor:UIColor.whiteColor forState:UIControlStateNormal];
    self.closeButton.titleLabel.font = [UIFont systemFontOfSize:16 weight:UIFontWeightSemibold];
    self.closeButton.accessibilityLabel = @"保存并返回游戏大厅";
    [self.closeButton addTarget:self action:@selector(requestClose) forControlEvents:UIControlEventTouchUpInside];
    // Every game fills the display. The event-driven games provide their own exit controls.
    WKWebViewConfiguration *configuration = [[WKWebViewConfiguration alloc] init];
    configuration.websiteDataStore = WKWebsiteDataStore.defaultDataStore;
    configuration.allowsInlineMediaPlayback = YES;
    configuration.mediaTypesRequiringUserActionForPlayback = WKAudiovisualMediaTypeNone;
    configuration.allowsAirPlayForMediaPlayback = NO;
    configuration.preferences.javaScriptCanOpenWindowsAutomatically = NO;
    if (self.isMojiang)
        [configuration.userContentController addScriptMessageHandler:self contentWorld:MojiangLinkWorld() name:MojiangLinkHandler];
    else [configuration.userContentController addScriptMessageHandler:self name:@"xanadu"];
    NSString *bridge = self.isCut ?
      @"(function(){function send(type,message){webkit.messageHandlers.xanadu.postMessage({type:type,message:message,generation:__XANADU_GENERATION__});}"
       "function save(operation,key,value){var r=JSON.parse(window.prompt('__xanadu_cut_save__',JSON.stringify({operation:operation,key:key,value:value,generation:__XANADU_GENERATION__})));"
       "if(!r||!r.ok)throw Error(r&&r.error||'Native save failed');return r;}"
       "window.CutTheRopeNative=Object.freeze({ready:function(){send('ready');},reportError:function(e){send('error',String(e));},reportSaveFailure:function(e){send('save-error',String(e));},"
       "readSave:function(k){return save('read',k).value;},writeSave:function(k,v){return save('write',k,v).ok;},removeSave:function(k){return save('remove',k).ok;}});})();" :
      [NSString stringWithFormat:@"window.%@=Object.freeze({postMessage:function(value){webkit.messageHandlers.xanadu.postMessage(Object.assign(JSON.parse(value),{generation:__XANADU_GENERATION__}));}});", self.isBombIt ? @"BombItNative" : @"LevelDevilNative"];
    // WKWebView owns a separate web audio session; match the Unity playback policy.
    self.bridgeSource = @"(function(){if(navigator.audioSession){try{navigator.audioSession.type='playback';}catch(e){console.warn('Web audio session:',e.message);}}})();";
    if (!self.isZhaoyun && !self.isMojiang) self.bridgeSource = [self.bridgeSource stringByAppendingString:bridge];
    __weak XanaduWebGameController *weakSelf = self;
    if (self.isMojiang) {
        XanaduMojiangWebView *web = [[XanaduMojiangWebView alloc] initWithFrame:CGRectZero configuration:configuration];
        web.escape = ^BOOL {
            XanaduWebGameController *owner = weakSelf;
            if (!owner || owner.finished || owner.fault) return NO;
            [owner requestClose];
            return YES;
        };
        UIScreenEdgePanGestureRecognizer *exit = [[UIScreenEdgePanGestureRecognizer alloc] initWithTarget:self action:@selector(mojiangExitGesture:)];
        exit.edges = UIRectEdgeLeft;
        [self.view addGestureRecognizer:exit];
        self.web = web;
    } else self.web = [[WKWebView alloc] initWithFrame:CGRectZero configuration:configuration];
    self.web.translatesAutoresizingMaskIntoConstraints = self.isMojiang;
    self.web.navigationDelegate = self; self.web.UIDelegate = self;
    self.web.opaque = YES; self.web.backgroundColor = UIColor.blackColor;
    self.web.scrollView.backgroundColor = UIColor.blackColor;
    self.web.scrollView.scrollEnabled = self.isMojiang; self.web.scrollView.bounces = NO;
    self.web.scrollView.contentInsetAdjustmentBehavior = UIScrollViewContentInsetAdjustmentNever;
    self.web.allowsBackForwardNavigationGestures = NO;
    [self.view addSubview:self.web];
    if (self.isMojiang) [self layoutMojiangViewport];
    else [NSLayoutConstraint activateConstraints:@[
        [self.web.leadingAnchor constraintEqualToAnchor:self.view.leadingAnchor],
        [self.web.trailingAnchor constraintEqualToAnchor:self.view.trailingAnchor],
        [self.web.topAnchor constraintEqualToAnchor:self.view.topAnchor],
        [self.web.bottomAnchor constraintEqualToAnchor:self.view.bottomAnchor]
    ]];
    if (self.isZhaoyun || self.isCut) {
        self.closeButton.hidden = YES;
        self.closeButton.backgroundColor = [UIColor colorWithWhite:0 alpha:.62];
        self.closeButton.layer.cornerRadius = 12;
        [self.view addSubview:self.closeButton];
        [NSLayoutConstraint activateConstraints:@[
            [self.closeButton.trailingAnchor constraintEqualToAnchor:self.view.safeAreaLayoutGuide.trailingAnchor constant:-12],
            [self.closeButton.topAnchor constraintEqualToAnchor:self.view.safeAreaLayoutGuide.topAnchor constant:8],
            [self.closeButton.widthAnchor constraintEqualToConstant:112],
            [self.closeButton.heightAnchor constraintEqualToConstant:44]
        ]];
    }
    self.loading = [[UILabel alloc] init]; self.loading.translatesAutoresizingMaskIntoConstraints = NO;
    self.loading.text = @"正在打开离线游戏…"; self.loading.textColor = UIColor.whiteColor;
    self.loading.backgroundColor = UIColor.blackColor; self.loading.textAlignment = NSTextAlignmentCenter;
    [self.view addSubview:self.loading];
    UIView *loadingBounds = self.isMojiang ? self.view : self.web;
    [NSLayoutConstraint activateConstraints:@[
        [self.loading.leadingAnchor constraintEqualToAnchor:loadingBounds.leadingAnchor], [self.loading.trailingAnchor constraintEqualToAnchor:loadingBounds.trailingAnchor],
        [self.loading.topAnchor constraintEqualToAnchor:loadingBounds.topAnchor], [self.loading.bottomAnchor constraintEqualToAnchor:loadingBounds.bottomAnchor]
    ]];
    [self setMediaSuspended:YES];
    NSString *origin = [NSString stringWithFormat:@"^http://127\\.0\\.0\\.1:%@/", self.server.entryURL.port];
    NSString *rules = JSONString(@[
        @{ @"trigger":@{@"url-filter":@"^https?://"}, @"action":@{@"type":@"block"} },
        @{ @"trigger":@{@"url-filter":origin}, @"action":@{@"type":@"ignore-previous-rules"} }
    ]);
    [WKContentRuleListStore.defaultStore compileContentRuleListForIdentifier:[@"xanadu-offline-" stringByAppendingString:self.game]
        encodedContentRuleList:rules completionHandler:^(WKContentRuleList *list, NSError *error) {
        XanaduWebGameController *owner = weakSelf;
        if (!owner || owner.finished) return;
        if (!list || error) { [owner showFailure:error.localizedDescription ?: @"无法配置离线资源规则。"]; return; }
        [owner.web.configuration.userContentController addContentRuleList:list]; [owner reloadPage];
    }];
    self.lastTick = NSProcessInfo.processInfo.systemUptime;
    self.timer = [NSTimer scheduledTimerWithTimeInterval:.25 repeats:YES block:^(__unused NSTimer *timer) { [weakSelf tick]; }];
}
- (void)mojiangExitGesture:(UIScreenEdgePanGestureRecognizer *)gesture
{
    if (gesture.state == UIGestureRecognizerStateEnded && [gesture translationInView:self.view].x >= 44)
        [self requestClose];
}
- (void)layoutMojiangViewport
{
    CGRect available = self.view.safeAreaLayoutGuide.layoutFrame;
    if (CGRectIsEmpty(available)) return;
    // The original opening dialog can extend past a short landscape viewport.
    // Give the unmodified page space, then fit its view and touches together.
    CGFloat scale = MIN(1, MIN(available.size.width / 800, available.size.height / 464));
    CGRect bounds = CGRectMake(0, 0, available.size.width / scale, available.size.height / scale);
    CGPoint center = CGPointMake(CGRectGetMidX(available), CGRectGetMidY(available));
    if (CGRectEqualToRect(self.web.bounds, bounds) && CGPointEqualToPoint(self.web.center, center)) return;
    self.web.bounds = bounds;
    self.web.center = center;
    self.web.transform = CGAffineTransformMakeScale(scale, scale);
}
- (void)viewDidAppear:(BOOL)animated
{
    [super viewDidAppear:animated];
    if (!UnityIsPaused()) { self.ownsUnityPause = YES; UnityPause(1); }
    if (@available(iOS 16.0, *)) {
        [self setNeedsUpdateOfSupportedInterfaceOrientations];
        UIInterfaceOrientationMask initial = self.isCut ? UIInterfaceOrientationMaskPortrait : self.supportedInterfaceOrientations;
        [self.view.window.windowScene requestGeometryUpdateWithPreferences:
            [[UIWindowSceneGeometryPreferencesIOS alloc] initWithInterfaceOrientations:initial]
            errorHandler:^(NSError *error) { NSLog(@"[XanaduWebGames] Orientation request: %@", error.localizedDescription); }];
    } else [UIViewController attemptRotationToDeviceOrientation];
}
- (void)viewSafeAreaInsetsDidChange
{
    [super viewSafeAreaInsetsDidChange];
    [self updateGameViewport];
}
- (void)viewDidLayoutSubviews
{
    [super viewDidLayoutSubviews];
    [self updateGameViewport];
}
- (void)updateGameViewport
{
    if (self.isMojiang) { [self layoutMojiangViewport]; return; }
    if (!self.ready || !self.hasFeedbackSettings || !self.web.window) return;
    CGRect bounds = self.web.bounds;
    UIEdgeInsets insets = self.view.safeAreaInsets;
    if (bounds.size.width <= 0 || bounds.size.height <= 0 ||
        (CGRectEqualToRect(bounds, self.viewportBounds) && UIEdgeInsetsEqualToEdgeInsets(insets, self.viewportInsets))) return;
    self.viewportBounds = bounds; self.viewportInsets = insets;
    NSString *script = [NSString stringWithFormat:
        @"window.%@.releaseInput();%@window.%@.setViewportInsets(%g*innerWidth/%g,%g*innerHeight/%g,%g*innerWidth/%g,%g*innerHeight/%g);true;",
         self.eventHostObject, self.isBombIt ? @"" : @"window.LevelDevilHost.setHallButtonFirstScreenOnly(true);", self.eventHostObject,
         insets.left, bounds.size.width, insets.top, bounds.size.height,
         insets.right, bounds.size.width, insets.bottom, bounds.size.height];
    [self evaluate:script completion:nil];
}
- (void)setMediaSuspended:(BOOL)suspended
{
    if (!self.web || self.mediaPlaybackSuspended == suspended) return;
    // WebKit counts suspend/resume requests. Repeated YES calls are not idempotent.
    self.mediaPlaybackSuspended = suspended;
    NSLog(@"[XanaduWebGames] %s media suspended=%d", self.game.UTF8String, suspended);
    [self.web setAllMediaPlaybackSuspended:suspended completionHandler:nil];
}
- (void)reloadPage
{
    self.generation++; self.lifecycleRevision++; self.ready = NO; self.configured = NO; self.polling = NO;
    [self clearFailureUI]; self.fault = NO; self.cutWriteFailed = NO; self.cutRetryPending = NO; self.pendingFailure = nil; self.exitRequest = nil;
    self.mojiangBackRequest = nil;
    self.viewportBounds = CGRectZero;
    self.loadingElapsed = 0; self.statusElapsed = 0; self.loading.hidden = NO; self.closeButton.enabled = YES;
    self.closeButton.hidden = YES;
    if (self.hasFeedbackSettings) {
        self.webFeedbackToken = NSUUID.UUID.UUIDString;
        self.webLastFeedbackRequest = nil; self.webLastFeedbackResult = nil; self.webLastHapticPress = 0;
    }
    [self.web.configuration.userContentController removeAllUserScripts];
    if (self.bridgeSource) {
        NSString *source = [self.bridgeSource stringByReplacingOccurrencesOfString:@"__XANADU_GENERATION__" withString:[@(self.generation) stringValue]];
        [self.web.configuration.userContentController addUserScript:[[WKUserScript alloc] initWithSource:source injectionTime:WKUserScriptInjectionTimeAtDocumentStart forMainFrameOnly:YES]];
    }
    if (self.isMojiang) [self installMojiangLinkRouting];
    [self setMediaSuspended:YES];
    self.navigation = [self.web loadRequest:[NSURLRequest requestWithURL:self.server.entryURL cachePolicy:NSURLRequestReloadIgnoringLocalCacheData timeoutInterval:30]];
}
- (void)installMojiangLinkRouting
{
    // The pinned web page renders the project link as an anchor. Keep its native
    // gesture separate from page scripts and never grant the page a URL bridge.
    NSString *source = [NSString stringWithFormat:
        @"(()=>{const url=%@;let pressed=null;let sent=false;"
        "const target=e=>{const a=e.target?.closest?.('a[href]');return a?.href===url?a:null;};"
        "const open=e=>{e.preventDefault();e.stopImmediatePropagation();if(sent)return;sent=true;"
        "setTimeout(()=>{sent=false;},500);webkit.messageHandlers.%@.postMessage({generation:%ld,url});};"
        "document.addEventListener('pointerdown',e=>{const a=target(e);pressed=e.isTrusted&&e.isPrimary&&e.button===0&&a?"
        "{a,id:e.pointerId,x:e.clientX,y:e.clientY}:null;},true);"
        "document.addEventListener('pointercancel',()=>{pressed=null;},true);"
        "document.addEventListener('pointerup',e=>{const p=pressed;pressed=null;"
        "if(e.isTrusted&&p&&p.id===e.pointerId&&p.a===target(e)&&Math.hypot(e.clientX-p.x,e.clientY-p.y)<=16)open(e);},true);"
        "document.addEventListener('click',e=>{if(e.isTrusted&&target(e))open(e);},true);"
        "document.addEventListener('keydown',e=>{if(e.isTrusted&&!e.repeat&&e.key==='Enter'&&target(e))open(e);},true);})();",
        JSONString(MojiangProjectURL), MojiangLinkHandler, (long)self.generation];
    WKUserScript *script = [[WKUserScript alloc] initWithSource:source injectionTime:WKUserScriptInjectionTimeAtDocumentStart
        forMainFrameOnly:YES inContentWorld:MojiangLinkWorld()];
    [self.web.configuration.userContentController addUserScript:script];
}
- (BOOL)trustedFrame:(WKFrameInfo *)frame
{
    return frame.isMainFrame && [frame.securityOrigin.protocol isEqual:@"http"] &&
        [frame.securityOrigin.host isEqual:@"127.0.0.1"] && frame.securityOrigin.port == self.server.entryURL.port.integerValue;
}
- (BOOL)isEntryURL:(NSURL *)url
{
    return [url.scheme isEqual:@"http"] && [url.host isEqual:@"127.0.0.1"] &&
        [url.port isEqual:self.server.entryURL.port] && [url.path isEqual:@"/index.html"] && !url.user && !url.password;
}
- (void)userContentController:(WKUserContentController *)controller didReceiveScriptMessage:(WKScriptMessage *)message
{
    if (self.finished || message.webView != self.web || ![self trustedFrame:message.frameInfo] || ![message.body isKindOfClass:NSDictionary.class]) return;
    NSDictionary *body = message.body;
    if (![body[@"generation"] isKindOfClass:NSNumber.class] || [body[@"generation"] integerValue] != self.generation) return;
    if (self.isMojiang) {
        if ([message.name isEqual:MojiangLinkHandler] && self.ready && self.active && !self.fault &&
            !self.mojiangExitConfirmation && [body[@"url"] isEqual:MojiangProjectURL]) {
            [UIApplication.sharedApplication openURL:[NSURL URLWithString:MojiangProjectURL] options:@{} completionHandler:nil];
        }
        return;
    }
    NSString *type = body[@"type"];
    if (self.hasFeedbackSettings && [type isEqual:@"feedback-settings"]) { [self receiveWebFeedbackSettings:body]; return; }
    if (self.hasFeedbackSettings && [type isEqual:@"haptic"]) { [self receiveWebHaptic:body]; return; }
    if ([type isEqual:@"ready"]) { [self becameReady]; return; }
    if (self.isCut && [type isEqual:@"save-error"]) {
        self.cutWriteFailed = YES;
        [self showFailure:[body[@"message"] isKindOfClass:NSString.class] ? body[@"message"] : @"本次进度尚未保存。"];
        return;
    }
    if ([type isEqual:@"exit-intent"]) { [self requestClose]; return; }
    if ([type isEqual:@"exit-ready"] && self.exitRequest && [body[@"requestId"] isEqual:self.exitRequest]) { [self finish:nil]; return; }
    if ([type isEqual:@"exit-error"] && self.exitRequest && [body[@"requestId"] isEqual:self.exitRequest]) {
        [self showFailure:[body[@"message"] isKindOfClass:NSString.class] ? body[@"message"] : (self.isBombIt ? @"游戏退出尚未完成。" : @"退出保存尚未完成。")]; return;
    }
    if ([type isEqual:@"error"] && ![body[@"recoverable"] boolValue])
        [self showFailure:[body[@"message"] isKindOfClass:NSString.class] ? body[@"message"] : @"游戏报告运行错误。"];
}
- (void)webView:(WKWebView *)webView runJavaScriptTextInputPanelWithPrompt:(NSString *)prompt defaultText:(NSString *)defaultText
    initiatedByFrame:(WKFrameInfo *)frame completionHandler:(void (^)(NSString *))completionHandler
{
    if (self.finished || webView != self.web || !self.isCut || ![self trustedFrame:frame] || ![prompt isEqual:@"__xanadu_cut_save__"] || defaultText.length > 2097152) { completionHandler(nil); return; }
    id request = [NSJSONSerialization JSONObjectWithData:[defaultText dataUsingEncoding:NSUTF8StringEncoding] options:0 error:nil];
    BOOL current = [request isKindOfClass:NSDictionary.class] && [request[@"generation"] isKindOfClass:NSNumber.class] && [request[@"generation"] integerValue] == self.generation;
    completionHandler(JSONString(current ? CutSave(request) : @{ @"ok":@NO, @"error":@"Invalid or expired save request" }));
}
- (void)webView:(WKWebView *)webView decidePolicyForNavigationAction:(WKNavigationAction *)action decisionHandler:(void (^)(WKNavigationActionPolicy))decisionHandler
{
    BOOL allowed = !self.finished && webView == self.web && action.targetFrame.isMainFrame && [self isEntryURL:action.request.URL];
    decisionHandler(allowed ? WKNavigationActionPolicyAllow : WKNavigationActionPolicyCancel);
}
- (WKWebView *)webView:(WKWebView *)webView createWebViewWithConfiguration:(WKWebViewConfiguration *)configuration forNavigationAction:(WKNavigationAction *)action windowFeatures:(WKWindowFeatures *)features { return nil; }
- (void)webView:(WKWebView *)webView didFinishNavigation:(WKNavigation *)navigation
{
    if (self.finished || webView != self.web || navigation != self.navigation) return;
    self.configured = YES;
    if (self.isZhaoyun) {
        NSString *script = [NSString stringWithFormat:@"window.XanaduZhaoyun.configure({soundEnabled:%@});", self.sound ? @"true" : @"false"];
        [self evaluate:script completion:^(id result, NSError *error) {
            if (error || ![result isKindOfClass:NSDictionary.class] || ![result[@"ok"] boolValue]) [self showFailure:error.localizedDescription ?: @"赵云与阿斗初始化失败。"];
            else [self applyState];
        }];
    } else { if (self.hasFeedbackSettings) [self syncWebFeedbackSettings]; [self applyState]; }
}
- (void)webView:(WKWebView *)webView didFailNavigation:(WKNavigation *)navigation withError:(NSError *)error { if (navigation == self.navigation && error.code != NSURLErrorCancelled) [self showFailure:error.localizedDescription]; }
- (void)webView:(WKWebView *)webView didFailProvisionalNavigation:(WKNavigation *)navigation withError:(NSError *)error { if (navigation == self.navigation && error.code != NSURLErrorCancelled) [self showFailure:error.localizedDescription]; }
- (void)webViewWebContentProcessDidTerminate:(WKWebView *)webView
{
    if (self.finished || self.web != webView) return;
    if (self.isCut) {
        // Only the old renderer held uncommitted writes. A fresh renderer must load the last durable save.
        self.generation++;
        self.cutWriteFailed = NO;
        self.cutRetryPending = NO;
        [self clearFailureUI];
    }
    self.ready = NO;
    NSString *message = self.isMojiang ? @"麻将页面已被系统停止。重新加载会打开新一局。" :
        self.isBombIt ? @"游戏页面已被系统停止。重新加载后可继续最近保存的闯关关卡，地图会重新生成。" :
        @"游戏页面已被系统停止。重新加载会恢复最近一次已保存的进度。";
    [self showFailure:message];
}
- (void)evaluate:(NSString *)script completion:(void (^)(id, NSError *))completion
{
    if (self.finished || !self.web) return;
    NSInteger epoch = self.generation; WKWebView *page = self.web;
    __weak XanaduWebGameController *weakSelf = self;
    [page evaluateJavaScript:script completionHandler:^(id result, NSError *error) {
        XanaduWebGameController *owner = weakSelf;
        if (!owner || owner.finished || epoch != owner.generation || page != owner.web) return;
        if (completion) completion(result, error);
        else if (error) [owner showFailure:error.localizedDescription];
    }];
}
- (void)becameReady
{
    if (self.ready || self.finished) return;
    self.ready = YES; self.loading.hidden = YES;
    NSLog(@"[XanaduWebGames] %s ready", self.game.UTF8String);
    [self updateGameViewport];
    if (self.hasFeedbackSettings) [self syncWebFeedbackSettings];
    [self applyState];
}

- (BOOL)webFeedbackForeground
{
    return self.hasFeedbackSettings && self.ready && self.active && !self.interrupted && !self.fault && !self.finished
        && !self.exitRequest && !self.failurePanel && self.web.window
        && UIApplication.sharedApplication.applicationState == UIApplicationStateActive;
}
- (void)syncWebFeedbackSettings
{
    if (self.finished || (!self.ready && !self.configured) || !self.webFeedbackToken) return;
    NSDictionary *settings = @{ @"token":self.webFeedbackToken, @"soundEnabled":@(self.sound), @"hapticsEnabled":@(self.webHaptics) };
    [self evaluate:[NSString stringWithFormat:@"window.%@.configureFeedback(%@);true;", self.eventHostObject, JSONString(settings)] completion:nil];
}
- (void)receiveWebFeedbackSettings:(NSDictionary *)body
{
    NSString *token = body[@"token"], *request = body[@"requestId"];
    if (![token isKindOfClass:NSString.class] || ![token isEqual:self.webFeedbackToken]
        || ![request isKindOfClass:NSString.class] || !request.length || request.length > 96
        || !WebFeedbackBoolean(body[@"soundEnabled"]) || !WebFeedbackBoolean(body[@"hapticsEnabled"])) return;
    if ([request isEqual:self.webLastFeedbackRequest] && self.webLastFeedbackResult) {
        [self sendWebFeedbackResult:self.webLastFeedbackResult]; return;
    }
    BOOL sound = [body[@"soundEnabled"] boolValue], haptics = [body[@"hapticsEnabled"] boolValue];
    BOOL canWrite = [self webFeedbackForeground];
    NSDictionary *beforeWrite = canWrite ? WebFeedbackReadPending() : nil;
    BOOL okay = canWrite && WebFeedbackWritePending(self.game, sound, haptics);
    BOOL preview = okay && !self.webHaptics && haptics;
    // Rename may have committed the new visible file before directory fsync
    // fails. Do not ACK old values that recovery would immediately overwrite.
    NSDictionary *observed = canWrite && !okay ? WebFeedbackReadPending() : nil;
    if (observed && beforeWrite && [observed[@"revision"] isEqual:beforeWrite[@"revision"]]) observed = nil;
    if (okay || observed) {
        self.sound = okay ? sound : [observed[@"soundEnabled"] boolValue];
        self.webHaptics = okay ? haptics : [observed[@"hapticsEnabled"] boolValue];
        [self applyState];
    }
    NSMutableDictionary *response = [@{ @"token":token, @"requestId":request, @"ok":@(okay),
        @"soundEnabled":@(self.sound), @"hapticsEnabled":@(self.webHaptics) } mutableCopy];
    if (!okay) response[@"error"] = @"设置保存尚未确认，请保持游戏在前台并重试。";
    self.webLastFeedbackRequest = request; self.webLastFeedbackResult = response;
    [self sendWebFeedbackResult:response];
    if (preview) [self pulseWebHaptic];
}
- (void)sendWebFeedbackResult:(NSDictionary *)response
{
    [self evaluate:[NSString stringWithFormat:@"window.%@.feedbackSettingsResult(%@);true;", self.eventHostObject, JSONString(response)] completion:nil];
}
- (void)receiveWebHaptic:(NSDictionary *)body
{
    id token = body[@"token"], press = body[@"pressId"];
    if (![token isKindOfClass:NSString.class] || ![token isEqual:self.webFeedbackToken]
        || ![body[@"kind"] isEqual:(self.isBombIt ? @"bomb-press" : @"jump-press")] || ![press isKindOfClass:NSNumber.class] || WebFeedbackBoolean(press)) return;
    double value = [press doubleValue];
    if (!isfinite(value) || value <= self.webLastHapticPress || value > INT32_MAX || floor(value) != value) return;
    self.webLastHapticPress = (NSInteger)value;
    // A previously queued DOWN must not pulse after a pause/settings transition.
    if (![self webFeedbackForeground] || !self.webHaptics) return;
    NSString *requestToken = self.webFeedbackToken;
    [self evaluate:[NSString stringWithFormat:@"(function(){var h=window.%@,s=h&&h.status();return !!(s&&s.active&&%@);})()", self.eventHostObject, self.isBombIt ? @"s.phase==='battle'" : @"s.gameplayActive"]
        completion:^(id result, NSError *error) {
            if (!error && [result isEqual:@YES] && [requestToken isEqual:self.webFeedbackToken]) [self pulseWebHaptic];
        }];
}
- (void)pulseWebHaptic
{
    if (![self webFeedbackForeground] || !self.webHaptics) return;
    double now = NSProcessInfo.processInfo.systemUptime;
    if (self.webLastHapticTime > 0 && now - self.webLastHapticTime < .04) return;
    self.webLastHapticTime = now;
    UIView *view = self.web;
    // UIKit honors System Haptics. The presented WK view, not the paused Unity
    // view underneath it, owns this one-shot feedback interaction.
    if (@available(iOS 17.5, *)) {
        UIImpactFeedbackGenerator *generator = [UIImpactFeedbackGenerator feedbackGeneratorWithStyle:UIImpactFeedbackStyleLight forView:view];
        [generator impactOccurred]; [view removeInteraction:generator];
    } else {
        UIImpactFeedbackGenerator *generator = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleLight];
        [generator impactOccurred];
#if !__has_feature(objc_arc)
        [generator release];
#endif
    }
}
- (void)tick
{
    double now = NSProcessInfo.processInfo.systemUptime, delta = MIN(1, MAX(0, now - self.lastTick)); self.lastTick = now;
    if (self.finished || !self.active || self.interrupted) return;
    if (self.pendingFailure && !self.failurePanel && !self.failureDetails && self.view.window) { [self showFailure:self.pendingFailure]; return; }
    if (self.fault) return;
    if (!self.ready) {
        self.loadingElapsed += delta;
        if (self.loadingElapsed > 60) { [self showFailure:@"离线游戏加载超时，请重试。"]; return; }
    }
    if (self.isMojiang) {
        if (!self.ready && self.configured && !self.polling) [self checkMojiangReady];
        return;
    }
    if (self.exitRequest) {
        self.exitElapsed += delta;
        if (self.exitElapsed > (self.isCut ? 3 : 10)) { [self showFailure:self.isBombIt ? @"游戏退出尚未确认，请重试。" : @"退出保存尚未确认，请重试；原有进度不会被清除。"]; return; }
    }
    if ((!self.isZhaoyun && !self.isCut) || !self.configured || self.polling || self.exitRequest || (self.isCut && !self.ready)) return;
    self.statusElapsed += delta;
    if (self.ready && self.statusElapsed < .25) return;
    self.statusElapsed = 0; self.polling = YES;
    [self evaluate:self.isZhaoyun ? @"window.XanaduZhaoyun.status();" : @"window.CutTheRopeOffline.status();" completion:^(id result, NSError *error) {
        self.polling = NO;
        if (error || ![result isKindOfClass:NSDictionary.class]) { [self showFailure:error.localizedDescription ?: @"游戏状态无效。"]; return; }
        self.closeButton.hidden = ![result[@"canReturnToHall"] boolValue];
        if (self.isCut) return;
        BOOL pageReady = [result[@"ready"] boolValue];
        NSString *failure = [result[@"error"] isKindOfClass:NSString.class] ? result[@"error"] : nil;
        if (failure.length) { self.ready = pageReady; [self showFailure:failure]; return; }
        if (pageReady) [self becameReady];
    }];
}
- (void)checkMojiangReady
{
    self.polling = YES;
    // The upstream loader hides #status before starting the game module.
    // A canvas inside its mount point confirms that the table has rendered.
    [self evaluate:@"(()=>{const status=document.getElementById('status');"
        "return {ready:!!(status?.hidden&&document.querySelector('#app canvas')),"
        "error:status?.classList.contains('failed')?status.textContent.trim():null};})()"
        completion:^(id result, NSError *error) {
            self.polling = NO;
            if (error || ![result isKindOfClass:NSDictionary.class]) {
                [self showFailure:error.localizedDescription ?: @"无法读取麻将页面的加载状态。"];
                return;
            }
            NSString *failure = [result[@"error"] isKindOfClass:NSString.class] ? result[@"error"] : nil;
            if (failure.length) [self showFailure:failure];
            else if ([result[@"ready"] boolValue]) [self becameReady];
        }];
}
- (void)resigned:(NSNotification *)notification { self.active = NO; [self applyState]; }
- (void)activated:(NSNotification *)notification { self.active = YES; self.lastTick = NSProcessInfo.processInfo.systemUptime; [self applyState]; }
- (void)audioInterrupted:(NSNotification *)notification
{
    dispatch_async(dispatch_get_main_queue(), ^{
        if (self.finished) return;
        self.interrupted = [notification.userInfo[AVAudioSessionInterruptionTypeKey] unsignedIntegerValue] == AVAudioSessionInterruptionTypeBegan;
        [self applyState];
    });
}
- (void)applyState
{
    if (self.finished || !self.web) return;
    BOOL active = self.active && !self.interrupted && !self.fault && !self.mojiangExitConfirmation;
    // A pending Level Devil exit must keep ticking its original save/transition.
    BOOL running = active && (!self.exitRequest || (!self.isZhaoyun && !self.isCut && !self.isBombIt));
    BOOL audible = running && self.sound && !self.exitRequest;
    [self setMediaSuspended:!audible];
    if (audible) XanaduAudio_PrepareSession();
    if (self.isMojiang) return;
    if (!self.configured && !self.ready) return;
    NSInteger revision = ++self.lifecycleRevision;
    NSString *script;
    if (self.isZhaoyun) script = [NSString stringWithFormat:@"window.XanaduZhaoyun.setActive(%@,%@);", running ? @"true" : @"false", self.fault ? @"false" : @"true"];
    else if (self.isCut) script = [NSString stringWithFormat:@"window.CutTheRopeOffline.setHostPaused(%@);window.CutTheRopeOffline.setSoundEnabled(%@);%@",
        running ? @"false" : @"true", audible ? @"true" : @"false", running || self.fault || self.exitRequest ? @"true;" : @"window.CutTheRopeOffline.flush();"];
    else script = [NSString stringWithFormat:@"%@window.%@.setHostState(%@,%@);true;",
        self.isBombIt ? @"" : @"window.LevelDevilHost.setHallButtonFirstScreenOnly(true);", self.eventHostObject,
        running ? @"true" : @"false", audible ? @"true" : @"false"];
    [self evaluate:script completion:^(id result, NSError *error) {
        if (revision != self.lifecycleRevision || self.fault) return;
        BOOL okay = self.isZhaoyun ? [result isKindOfClass:NSDictionary.class] && [result[@"ok"] boolValue] : [result isEqual:@YES];
        if (error || !okay) [self showFailure:error.localizedDescription ?: (self.isBombIt ? @"暂停操作尚未完成，请重试。" : @"保存或暂停尚未完成，请重试。")];
    }];
}
- (void)requestClose
{
    if (self.finished || self.exitRequest || self.fault) return;
    if (!self.ready) { [self finish:nil]; return; }
    if (self.isMojiang) {
        if (self.mojiangExitConfirmation) [self cancelMojiangExit];
        else [self requestMojiangBack];
        return;
    }
    self.exitRequest = NSUUID.UUID.UUIDString; self.exitElapsed = 0; self.closeButton.enabled = NO;
    NSString *request = self.exitRequest;
    [self applyState];
    if (self.isZhaoyun || self.isCut) {
        NSString *script = self.isZhaoyun ? @"window.XanaduZhaoyun.exit();" :
            @"window.CutTheRopeOffline.flush();";
        [self evaluate:script completion:^(id result, NSError *error) {
            if (![self.exitRequest isEqual:request]) return;
            BOOL okay = self.isZhaoyun ? [result isKindOfClass:NSDictionary.class] && [result[@"ok"] boolValue] : [result isEqual:@YES];
            if (error || !okay) [self showFailure:error.localizedDescription ?: @"退出保存失败，请重试保存。"];
            else [self finish:nil];
        }];
    } else [self evaluate:[NSString stringWithFormat:@"window.%@.requestExit(%@);true;", self.eventHostObject, JSONString(request)] completion:nil];
}
- (void)requestMojiangBack
{
    if (self.mojiangBackRequest) return;
    if (![self isEntryURL:self.web.backForwardList.backItem.URL]) { [self showMojiangExitConfirmation]; return; }

    NSString *request = self.mojiangBackRequest = NSUUID.UUID.UUIDString;
    // Same-URL entries from the pinned NSH runtime may describe a mandatory
    // round prompt that immediately restores itself on browser Back.
    NSString *query = @"(()=>{const modal = Array.from(document.querySelectorAll('.nsh-root > [aria-modal=true]'))"
        ".filter(node=>node._kind==='modal'&&!node._leaving).pop();"
        "return Number.isInteger(history.state?.nsh)&&history.state.nsh>0&&modal?._modal?.closeOnEscape!==false;})();";
    [self evaluate:query completion:^(id result, NSError *error) {
        [self settleMojiangBack:request closeWebLayer:!error && [result isEqual:@YES]];
    }];
    dispatch_after(dispatch_time(DISPATCH_TIME_NOW, 700 * NSEC_PER_MSEC), dispatch_get_main_queue(), ^{
        [self settleMojiangBack:request closeWebLayer:NO];
    });
}
- (void)settleMojiangBack:(NSString *)request closeWebLayer:(BOOL)closeWebLayer
{
    if (![self.mojiangBackRequest isEqual:request]) return;
    self.mojiangBackRequest = nil;
    if (self.finished || self.fault || !self.ready || !self.active) return;
    if (closeWebLayer && [self isEntryURL:self.web.backForwardList.backItem.URL]) {
        [self evaluate:@"if (history.state?.nsh > 0) history.back();" completion:nil];
    } else [self showMojiangExitConfirmation];
}
- (void)retry
{
    if (self.isCut && (self.ready || self.cutWriteFailed)) {
        if (!self.fault || self.cutRetryPending) return;
        self.cutRetryPending = YES;
        [self clearFailureUI];
        self.pendingFailure = nil;
        BOOL needsReload = !self.ready;
        [self evaluate:@"window.CutTheRopeOffline.retrySave();" completion:^(id result, NSError *error) {
            self.cutRetryPending = NO;
            if (error || ![result isEqual:@YES]) { [self showFailure:error.localizedDescription ?: @"保存仍未完成，请重试。"]; return; }
            self.cutWriteFailed = NO;
            if (self.exitRequest) [self finish:nil];
            else if (needsReload) [self reloadPage];
            else { [self clearFailureUI]; self.fault = NO; self.pendingFailure = nil; [self applyState]; }
        }];
        return;
    }
    [self clearFailureUI]; self.pendingFailure = nil; self.fault = NO;
    if (self.isMojiang || !self.ready) { [self reloadPage]; return; }
    BOOL closing = self.exitRequest != nil;
    self.exitRequest = nil; self.closeButton.enabled = YES;
    // Clear only the failed host transaction. Preserve original gameplay state.
    if (!self.isZhaoyun) {
        [self evaluate:[NSString stringWithFormat:@"window.%@.cancelExit();true;", self.eventHostObject] completion:^(__unused id result, NSError *error) {
            if (error) [self showFailure:error.localizedDescription];
            else { [self applyState]; if (closing) [self requestClose]; }
        }];
    } else {
        [self evaluate:@"window.XanaduZhaoyun.setActive(false);" completion:^(id result, NSError *error) {
            BOOL okay = [result isKindOfClass:NSDictionary.class] && [result[@"ok"] boolValue];
            if (error || !okay) { if (closing) self.exitRequest = NSUUID.UUID.UUIDString; [self showFailure:error.localizedDescription ?: @"保存仍未完成，请重试。"]; }
            else if (closing) [self requestClose];
            else [self applyState];
        }];
    }
}
- (void)showFailure:(NSString *)message
{
    if (self.finished) return;
    [self clearMojiangExitConfirmation];
    BOOL firstFailure = !self.fault;
    self.fault = YES; self.pendingFailure = message ?: @"游戏暂时无法继续。";
    // Failure reporting pauses once. It must not implicitly retry the failed write.
    if (firstFailure) {
        [self setMediaSuspended:YES];
        [self applyState];
    }
    if (self.failurePanel || self.failureDetails || !self.active || !self.view.window) return;
    NSString *title = self.isBombIt || self.isMojiang ? @"游戏暂时无法继续" : @"游戏尚未完成保存或加载";
    self.failurePanel = [self showHostCard:title message:self.pendingFailure dismiss:@selector(dismissFailure)
        actions:^(UIStackView *items) {
            BOOL canRetrySave = !self.isMojiang && (self.ready || self.cutWriteFailed);
            [items addArrangedSubview:[self failureButton:canRetrySave ? (self.isBombIt ? @"重试" : @"重试保存") : @"重新加载" action:@selector(retry)]];
            [items addArrangedSubview:[self failureButton:canRetrySave && !self.isBombIt ? @"返回大厅（未确认本次保存）" : @"返回大厅" action:@selector(leaveAfterFailure)]];
            if (self.exitRequest && !self.isZhaoyun && !self.isCut)
                [items addArrangedSubview:[self failureButton:@"留在游戏" action:@selector(cancelFailedExit)]];
            else [items addArrangedSubview:[self failureButton:@"关闭" action:@selector(collapseFailure)]];
        }];
}
- (XanaduWebCardOverlay *)showHostCard:(NSString *)heading message:(NSString *)message dismiss:(SEL)dismiss
    actions:(void (^)(UIStackView *))actions
{
    self.web.userInteractionEnabled = NO;
    XanaduWebCardOverlay *overlay = [[XanaduWebCardOverlay alloc] initWithFrame:self.view.bounds];
    overlay.autoresizingMask = UIViewAutoresizingFlexibleWidth | UIViewAutoresizingFlexibleHeight;
    overlay.accessibilityViewIsModal = YES;
    [self.view addSubview:overlay];

    UIButton *scrim = [UIButton buttonWithType:UIButtonTypeCustom];
    scrim.frame = overlay.bounds;
    scrim.autoresizingMask = UIViewAutoresizingFlexibleWidth | UIViewAutoresizingFlexibleHeight;
    scrim.backgroundColor = [UIColor colorWithWhite:0 alpha:.40];
    scrim.isAccessibilityElement = NO;
    [scrim addTarget:self action:dismiss forControlEvents:UIControlEventTouchUpInside];
    [overlay addSubview:scrim];

    UIScrollView *card = [[UIScrollView alloc] init];
    card.translatesAutoresizingMaskIntoConstraints = NO;
    card.backgroundColor = [UIColor colorWithRed:.98 green:.98 blue:.96 alpha:1];
    card.layer.cornerRadius = 16;
    card.clipsToBounds = YES;
    [overlay addSubview:card];
    UIStackView *items = [[UIStackView alloc] init];
    items.axis = UILayoutConstraintAxisVertical;
    items.spacing = 8;
    items.translatesAutoresizingMaskIntoConstraints = NO;
    [card addSubview:items];
    UILayoutGuide *safe = overlay.safeAreaLayoutGuide;
    NSLayoutConstraint *width = [card.widthAnchor constraintEqualToConstant:340];
    width.priority = UILayoutPriorityDefaultHigh;
    NSLayoutConstraint *height = [card.heightAnchor constraintEqualToAnchor:items.heightAnchor constant:36];
    height.priority = UILayoutPriorityDefaultHigh;
    [NSLayoutConstraint activateConstraints:@[
        width, height, [card.centerXAnchor constraintEqualToAnchor:safe.centerXAnchor],
        [card.centerYAnchor constraintEqualToAnchor:safe.centerYAnchor],
        [card.widthAnchor constraintLessThanOrEqualToAnchor:safe.widthAnchor constant:-32],
        [card.heightAnchor constraintLessThanOrEqualToAnchor:safe.heightAnchor constant:-24],
        [items.leadingAnchor constraintEqualToAnchor:card.contentLayoutGuide.leadingAnchor constant:18],
        [items.trailingAnchor constraintEqualToAnchor:card.contentLayoutGuide.trailingAnchor constant:-18],
        [items.topAnchor constraintEqualToAnchor:card.contentLayoutGuide.topAnchor constant:18],
        [items.bottomAnchor constraintEqualToAnchor:card.contentLayoutGuide.bottomAnchor constant:-18],
        [items.widthAnchor constraintEqualToAnchor:card.frameLayoutGuide.widthAnchor constant:-36]
    ]];
    UILabel *title = [[UILabel alloc] init];
    title.text = heading;
    title.textAlignment = NSTextAlignmentNatural;
    title.numberOfLines = 0;
    title.font = [[UIFontMetrics metricsForTextStyle:UIFontTextStyleHeadline] scaledFontForFont:[UIFont systemFontOfSize:16 weight:UIFontWeightSemibold]];
    title.adjustsFontForContentSizeCategory = YES;
    title.textColor = [UIColor colorWithWhite:.12 alpha:1];
    [items addArrangedSubview:title];
    UILabel *detail = [[UILabel alloc] init];
    detail.text = message;
    detail.textAlignment = NSTextAlignmentNatural;
    detail.numberOfLines = 0;
    detail.font = [[UIFontMetrics metricsForTextStyle:UIFontTextStyleSubheadline] scaledFontForFont:[UIFont systemFontOfSize:14]];
    detail.adjustsFontForContentSizeCategory = YES;
    detail.textColor = [UIColor colorWithWhite:.25 alpha:1];
    [items addArrangedSubview:detail];
    [items setCustomSpacing:16 afterView:detail];
    actions(items);
    UIAccessibilityPostNotification(UIAccessibilityScreenChangedNotification, title);
    return overlay;
}
- (UIButton *)failureButton:(NSString *)caption action:(SEL)action
{
    return [self hostCardButton:caption action:action primary:action == @selector(retry)];
}
- (UIButton *)hostCardButton:(NSString *)caption action:(SEL)action primary:(BOOL)primary
{
    UIButton *button = [UIButton buttonWithType:UIButtonTypeSystem];
    [button setTitle:caption forState:UIControlStateNormal];
    button.titleLabel.font = [[UIFontMetrics metricsForTextStyle:UIFontTextStyleBody] scaledFontForFont:[UIFont systemFontOfSize:14 weight:UIFontWeightSemibold]];
    button.titleLabel.adjustsFontForContentSizeCategory = YES;
    button.titleLabel.numberOfLines = 0;
    button.titleLabel.textAlignment = NSTextAlignmentCenter;
    UIColor *ink = [UIColor colorWithRed:.12 green:.28 blue:.22 alpha:1];
    button.backgroundColor = primary ? ink : [UIColor colorWithRed:.89 green:.93 blue:.90 alpha:1];
    button.tintColor = primary ? UIColor.whiteColor : ink;
    button.layer.cornerRadius = 8;
    [button.heightAnchor constraintGreaterThanOrEqualToConstant:44].active = YES;
    [button addTarget:self action:action forControlEvents:UIControlEventTouchUpInside];
    return button;
}
- (void)showMojiangExitConfirmation
{
    self.mojiangExitConfirmation = [self showHostCard:@"返回大厅？" message:@"返回后会结束当前牌桌。"
        dismiss:@selector(cancelMojiangExit) actions:^(UIStackView *items) {
            [items addArrangedSubview:[self hostCardButton:@"继续游戏" action:@selector(cancelMojiangExit) primary:NO]];
            [items addArrangedSubview:[self hostCardButton:@"返回大厅" action:@selector(confirmMojiangExit) primary:YES]];
        }];
    __weak XanaduWebGameController *weakSelf = self;
    self.mojiangExitConfirmation.escape = ^BOOL {
        XanaduWebGameController *owner = weakSelf;
        if (!owner || !owner.mojiangExitConfirmation) return NO;
        [owner cancelMojiangExit];
        return YES;
    };
    [self applyState];
}
- (void)clearMojiangExitConfirmation
{
    if (!self.mojiangExitConfirmation) return;
    [self.mojiangExitConfirmation removeFromSuperview];
    self.mojiangExitConfirmation = nil;
    self.web.userInteractionEnabled = YES;
}
- (void)cancelMojiangExit
{
    [self clearMojiangExitConfirmation];
    [self applyState];
    UIAccessibilityPostNotification(UIAccessibilityScreenChangedNotification, self.web);
}
- (void)confirmMojiangExit
{
    if (self.mojiangExitConfirmation) [self finish:nil];
}
- (void)clearFailureUI
{
    [self.failurePanel removeFromSuperview]; self.failurePanel = nil;
    [self.failureDetails removeFromSuperview]; self.failureDetails = nil;
    self.web.userInteractionEnabled = YES;
}
- (void)dismissFailure
{
    if (self.exitRequest && !self.isZhaoyun && !self.isCut) [self cancelFailedExit];
    else [self collapseFailure];
}
- (void)collapseFailure
{
    if (!self.failurePanel) return;
    [self.failurePanel removeFromSuperview]; self.failurePanel = nil;
    UIButton *details = [self failureButton:@"查看错误详情" action:@selector(reopenFailure)];
    self.failureDetails = details;
    details.translatesAutoresizingMaskIntoConstraints = NO;
    [self.view addSubview:details];
    [NSLayoutConstraint activateConstraints:@[
        [details.centerXAnchor constraintEqualToAnchor:self.view.safeAreaLayoutGuide.centerXAnchor],
        [details.bottomAnchor constraintEqualToAnchor:self.view.safeAreaLayoutGuide.bottomAnchor constant:-12],
        [details.widthAnchor constraintGreaterThanOrEqualToConstant:156]
    ]];
    UIAccessibilityPostNotification(UIAccessibilityScreenChangedNotification, details);
}
- (void)reopenFailure
{
    [self.failureDetails removeFromSuperview]; self.failureDetails = nil;
    [self showFailure:self.pendingFailure];
}
- (void)leaveAfterFailure { [self finish:self.pendingFailure]; }
- (void)cancelFailedExit
{
    [self clearFailureUI]; self.pendingFailure = nil; self.fault = NO; self.exitRequest = nil; self.closeButton.enabled = YES;
    [self evaluate:[NSString stringWithFormat:@"window.%@.cancelExit();true;", self.eventHostObject] completion:^(__unused id result, NSError *error) {
        if (error) [self showFailure:error.localizedDescription]; else [self applyState];
    }];
}
- (void)finish:(NSString *)error
{
    if (self.finished) return;
    [self clearMojiangExitConfirmation];
    [self clearFailureUI];
    self.finished = YES; self.generation++; self.lifecycleRevision++;
    [self.timer invalidate]; self.timer = nil; [NSNotificationCenter.defaultCenter removeObserver:self];
    [self setMediaSuspended:YES];
    [self.web stopLoading]; self.web.navigationDelegate = nil; self.web.UIDelegate = nil; self.navigation = nil;
    if (self.isMojiang)
        [self.web.configuration.userContentController removeScriptMessageHandlerForName:MojiangLinkHandler contentWorld:MojiangLinkWorld()];
    else [self.web.configuration.userContentController removeScriptMessageHandlerForName:@"xanadu"];
    [self.web removeFromSuperview]; self.web = nil;
    [self.server stop];
    UIApplication.sharedApplication.idleTimerDisabled = self.previousIdleTimerDisabled;
    void (^complete)(void) = ^{
        LastError = error; Running = NO;
        if (self.ownsUnityPause) { self.ownsUnityPause = NO; UnityPause(0); }
        if (CurrentGame == self) CurrentGame = nil;
        NSLog(@"[XanaduWebGames] %@ closed%@", self.game, error ? [@": " stringByAppendingString:error] : @"");
    };
    if (self.presentingViewController) [self.presentingViewController dismissViewControllerAnimated:NO completion:complete];
    else complete();
}
@end

static int OnMain(int (^operation)(void))
{
    if (NSThread.isMainThread) return operation();
    __block int value; dispatch_sync(dispatch_get_main_queue(), ^{ value = operation(); }); return value;
}
static int OpenWebGame(NSString *game, NSString *path, BOOL sound, BOOL haptics)
{
    return OnMain(^int {
        if (Running) return 0;
        if ([game isEqual:@"mojiang"]) {
            // The bundled web release uses import maps and Canvas roundRect.
            BOOL webRuntimeSupported = NO;
            if (@available(iOS 16.4, *)) webRuntimeSupported = YES;
            if (!webRuntimeSupported) {
                LastError = @"mojiang_requires_ios_16_4";
                return 0;
            }
        }
        NSDictionary *ports = @{ @"zhaoyun-adou":@24681, @"cut-the-rope":@24682, @"level-devil":@24683, @"bomb-it":@24684, @"mojiang":@24685 };
        NSNumber *port = ports[game ?: @""];
        if (!port || !path.length || UIApplication.sharedApplication.applicationState != UIApplicationStateActive) { LastError = @"游戏参数无效或应用不在前台。"; return 0; }
        Running = YES; LastError = nil;
        XanaduWebGameController *owner = [[XanaduWebGameController alloc] init];
        owner.game = game; owner.sound = sound;
        if ([game isEqual:@"bomb-it"] || [game isEqual:@"level-devil"]) {
            // Unity imports the newest pending revision before opening. Its
            // explicit values also include any later hall preference changes.
            owner.webHaptics = haptics;
        }
        owner.server = [[XanaduWebAssetServer alloc] initWithRoot:path port:port.unsignedShortValue];
        if (owner.isMojiang) {
            // The unchanged NSH runtime uses a blank iframe, an inline import
            // map and Blob modules, with WASM and game assets from this origin.
            owner.server.documentContentSecurityPolicy =
                @"default-src 'none'; script-src 'self' blob: 'unsafe-inline' 'wasm-unsafe-eval'; "
                "style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; font-src 'self' data: blob:; "
                "media-src 'self' blob: data:; connect-src 'self' blob:; frame-src 'self' about: blob:; "
                "worker-src 'none'; base-uri 'self'; form-action 'none'";
        }
        CurrentGame = owner;
        dispatch_async(dispatch_get_global_queue(QOS_CLASS_USER_INITIATED, 0), ^{
            @autoreleasepool {
                NSError *error = nil; BOOL ready = [owner.server start:&error];
                dispatch_async(dispatch_get_main_queue(), ^{
                    if (CurrentGame != owner) { [owner.server stop]; return; }
                    if (!ready) { LastError = error.localizedDescription; Running = NO; CurrentGame = nil; return; }
                    [owner open];
                });
            }
        });
        return 1;
    });
}
extern "C" int XanaduWebGame_Open(const char *identifier, const char *root, int soundEnabled)
{
    NSString *game = identifier ? [NSString stringWithUTF8String:identifier] : nil;
    NSString *path = root ? [NSString stringWithUTF8String:root] : nil;
    return OpenWebGame(game, path, soundEnabled != 0, NO);
}
extern "C" int XanaduBombIt_Open(const char *root, int soundEnabled, int hapticsEnabled)
{
    NSString *path = root ? [NSString stringWithUTF8String:root] : nil;
    return OpenWebGame(@"bomb-it", path, soundEnabled != 0, hapticsEnabled != 0);
}
extern "C" int XanaduLevelDevil_Open(const char *root, int soundEnabled, int hapticsEnabled)
{
    NSString *path = root ? [NSString stringWithUTF8String:root] : nil;
    return OpenWebGame(@"level-devil", path, soundEnabled != 0, hapticsEnabled != 0);
}
extern "C" const char *XanaduWebFeedback_ReadPending(void)
{
    OnMain(^int {
        NSDictionary *pending = WebFeedbackReadPending();
        BombItPendingJSON = pending ? JSONString(pending) : @""; return 1;
    });
    return BombItPendingJSON.UTF8String;
}
extern "C" int XanaduWebFeedback_Acknowledge(const char *identifier)
{
    NSString *revision = identifier ? [NSString stringWithUTF8String:identifier] : nil;
    return OnMain(^int { return WebFeedbackAcknowledge(revision) ? 1 : 0; });
}
// Existing Bomb It callers remain binary-compatible during the shared migration.
extern "C" const char *XanaduBombIt_ReadPendingFeedback(void) { return XanaduWebFeedback_ReadPending(); }
extern "C" int XanaduBombIt_AcknowledgePendingFeedback(const char *identifier) { return XanaduWebFeedback_Acknowledge(identifier); }
extern "C" int XanaduWebGame_GetRequestedOrientation(void)
{
    // 5 is managed ScreenOrientation.AutoRotation; Unity's native fixed enum has no auto value.
    return OnMain(^int { return UnityShouldAutorotate() ? 5 : UnityRequestedScreenOrientation(); });
}
extern "C" int XanaduWebGame_IsRunning(void) { return OnMain(^int { return Running ? 1 : 0; }); }
extern "C" const char *XanaduWebGame_LastError(void) { return LastError.UTF8String; }
