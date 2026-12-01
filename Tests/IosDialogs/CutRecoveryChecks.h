// Runs against the attached WKWebView, production loopback server and the real atomic save path.
static void WaitForCut(BOOL (^condition)(void), NSString *message) {
    NSDate *deadline = [NSDate dateWithTimeIntervalSinceNow:45];
    while (!condition() && deadline.timeIntervalSinceNow > 0)
        [NSRunLoop.currentRunLoop runUntilDate:[NSDate dateWithTimeIntervalSinceNow:.03]];
    NSCAssert(condition(), @"%@", message);
}

static id EvaluateCut(WKWebView *web, NSString *script) {
    __block BOOL done = NO;
    __block id value;
    __block NSError *failure;
    [web evaluateJavaScript:script completionHandler:^(id result, NSError *error) {
        value = result; failure = error; done = YES;
    }];
    WaitForCut(^BOOL{ return done; }, @"WebKit evaluation timed out");
    NSCAssert(!failure, @"%@", failure);
    return value;
}

static XanaduWebGameController *OpenCountedCut(UIView *container, NSString *gamePath) {
    XanaduWebGameController *controller = [XanaduWebGameController new];
    controller.game = @"cut-the-rope";
    controller.active = YES;
    controller.server = [[XanaduWebAssetServer alloc] initWithRoot:gamePath port:31983];
    NSError *error = nil;
    NSCAssert([controller.server start:&error], @"%@", error);
    controller.view.frame = container.bounds;
    // Count calls to the real serializer registered by the offline game.
    controller.bridgeSource = [controller.bridgeSource stringByAppendingString:
        @"window.__qaSerializations=0;window.__qaSaveTraces=[];Object.defineProperty(window,'CutTheRopeOffline',{configurable:true,set(api){"
         "const observed=Object.assign({},api,{attachGame(save,...rest){return api.attachGame((...args)=>{"
         "window.__qaSerializations++;window.__qaSaveTraces.push(String(new Error().stack));return save(...args);},...rest);}});"
         "Object.defineProperty(window,'CutTheRopeOffline',{value:observed});}});"];
    [container addSubview:controller.view];
    return controller;
}

static void CheckCutMigrationRetry(UIView *container, NSString *gamePath) {
    NSString *key = @"startup-migration-auxiliary";
    NSString *value = @"migration replayed before page replacement";
    NSFileManager *files = NSFileManager.defaultManager;
    NSURL *support = [files URLsForDirectory:NSApplicationSupportDirectory inDomains:NSUserDomainMask].firstObject;
    NSURL *dir = [support URLByAppendingPathComponent:@"XanaduWebGames/cut-the-rope"];
    NSString *name = [[[key dataUsingEncoding:NSUTF8StringEncoding] base64EncodedStringWithOptions:0] stringByReplacingOccurrencesOfString:@"/" withString:@"_"];
    NSURL *blocked = [dir URLByAppendingPathComponent:name];
    NSError *error = nil;
    [files removeItemAtURL:blocked error:nil];
    NSCAssert([files createDirectoryAtURL:blocked withIntermediateDirectories:YES attributes:nil error:&error], @"%@", error);
    NSCAssert([@"block replacement" writeToURL:[blocked URLByAppendingPathComponent:@"marker"] atomically:YES encoding:NSUTF8StringEncoding error:&error], @"%@", error);
    XanaduWebGameController *controller = OpenCountedCut(container, gamePath);
    controller.bridgeSource = [controller.bridgeSource stringByReplacingOccurrencesOfString:@"return api.attachGame("
        withString:[NSString stringWithFormat:@"if(!sessionStorage.qaMigration){sessionStorage.qaMigration=1;GameInterface.storage.setItem(%@,%@);}return api.attachGame(", JSONString(key), JSONString(value)]];
    @try {
        WaitForCut(^BOOL{ return controller.fault && controller.failurePanel; }, @"Startup write fault appears before the game is ready");
        NSCAssert(!controller.ready && controller.cutWriteFailed, @"An early disk write keeps the migration page");
        NSInteger generation = controller.generation;
        [controller dismissFailure];
        NSCAssert(controller.failureDetails && !controller.finished, @"Outside tap retains the unfinished migration");
        [controller.failureDetails sendActionsForControlEvents:UIControlEventTouchUpInside];
        [controller retry];
        WaitForCut(^BOOL{ return !controller.cutRetryPending && controller.fault && controller.failurePanel; }, @"Repeated failure can be retried in place");
        NSCAssert(controller.generation == generation && !controller.ready, @"The pending auxiliary key survives a second failed write");
        NSCAssert([files removeItemAtURL:blocked error:&error], @"%@", error);
        [controller retry];
        WaitForCut(^BOOL{ return controller.ready; }, @"Startup resumes after durable replay and reload");
        NSCAssert(controller.generation == generation + 1 && [CutSave(@{@"operation":@"read", @"key":key})[@"value"] isEqual:value],
                  @"The original auxiliary value is on disk before the replacement page starts");
    } @finally {
        [controller finish:nil];
        [controller.view removeFromSuperview];
        [files removeItemAtURL:blocked error:nil];
    }
}

static void CheckCutDiskRecovery(UIView *container, NSURL *docs, NSString *gamePath) {
    XanaduWebGameController *loading = OpenCountedCut(container, gamePath);
    id previous = CutSave(@{@"operation":@"read", @"key":@"CTR"})[@"value"];
    [loading requestClose];
    NSCAssert(loading.finished && !loading.ready && [CutSave(@{@"operation":@"read", @"key":@"CTR"})[@"value"] isEqual:previous],
              @"Exit before ready preserves the existing save");
    [loading.view removeFromSuperview];
    CheckCutMigrationRetry(container, gamePath);
    XanaduWebGameController *controller = OpenCountedCut(container, gamePath);
    WKWebView *web = controller.web;
    WaitForCut(^BOOL{ return controller.ready || controller.fault; }, @"Offline game never reported ready");
    NSCAssert(controller.ready && !controller.fault, @"%@", controller.pendingFailure);
    EvaluateCut(web, @"window.__qaSerializations=0;window.__qaSaveTraces=[]");
    [controller requestClose];
    [controller requestClose];
    WaitForCut(^BOOL{ return controller.finished; }, @"Successful exit returns to hall");
    NSCAssert([EvaluateCut(web, @"window.__qaSerializations") isEqual:@1], @"One ready exit calls the game serializer exactly once: %@", EvaluateCut(web, @"window.__qaSaveTraces"));
    [controller.view removeFromSuperview];
    controller = OpenCountedCut(container, gamePath);
    web = controller.web;
    WaitForCut(^BOOL{ return controller.ready || controller.fault; }, @"Offline game never reported ready");
    NSCAssert(controller.ready && !controller.fault, @"%@", controller.pendingFailure);
    NSCAssert([EvaluateCut(controller.web, @"window.__qaPage=1;CutTheRopeOffline.flush();") isEqual:@YES],
              @"Initial durable game save");
    NSFileManager *files = NSFileManager.defaultManager;
    NSURL *support = [files URLsForDirectory:NSApplicationSupportDirectory inDomains:NSUserDomainMask].firstObject;
    NSURL *directory = [support URLByAppendingPathComponent:@"XanaduWebGames/cut-the-rope"];
    NSURL *parked = [support URLByAppendingPathComponent:NSUUID.UUID.UUIDString];
    NSError *error = nil;
    for (NSNumber *exit in @[@NO, @YES]) {
        EvaluateCut(web, @"window.__qaSerializations=0");
        NSCAssert([files moveItemAtURL:directory toURL:parked error:&error], @"%@", error);
        @try {
            NSCAssert([[NSData data] writeToURL:directory options:0 error:&error], @"%@", error);
            if (exit.boolValue) [controller requestClose]; else [controller resigned:nil];
            WaitForCut(^BOOL{ return controller.fault; }, @"Real write failure recorded before leaving this page");
            if (!exit.boolValue) [controller activated:nil];
            WaitForCut(^BOOL{ return controller.failurePanel != nil; }, @"Recovery card appears after foregrounding");
            NSCAssert([EvaluateCut(controller.web, @"GameInterface.isPaused()") isEqual:@YES], @"Failure pauses game");
            [controller dismissFailure];
            NSCAssert(controller.failureDetails && !controller.finished, @"Scrim retains the paused page and details");
            [controller.failureDetails sendActionsForControlEvents:UIControlEventTouchUpInside];
            [controller retry];
            WaitForCut(^BOOL{ return controller.fault && controller.failurePanel; }, @"Second failed write can be retried");
            NSCAssert([EvaluateCut(web, @"window.__qaSerializations") isEqual:@1], @"The first fault serializes once; a failed replay retains the pending write");
            UIGraphicsImageRenderer *renderer = [[UIGraphicsImageRenderer alloc] initWithBounds:controller.view.bounds];
            NSData *capture = [renderer PNGDataWithActions:^(UIGraphicsImageRendererContext *context) {
                [controller.view drawViewHierarchyInRect:controller.view.bounds afterScreenUpdates:YES];
            }];
            NSString *name = exit.boolValue ? @"cut-wk-exit-save.png" : @"cut-wk-background-save.png";
            NSCAssert([capture writeToURL:[docs URLByAppendingPathComponent:name] atomically:YES], @"Write capture");
        } @finally {
            [files removeItemAtURL:directory error:nil];
            NSCAssert([files moveItemAtURL:parked toURL:directory error:&error], @"%@", error);
        }
        [controller retry];
        if (exit.boolValue) {
            WaitForCut(^BOOL{ return controller.finished; }, @"Successful retry finishes pending exit");
            NSCAssert([EvaluateCut(web, @"window.__qaSerializations") isEqual:@2], @"Successful exit retry serializes the live progress exactly once more");
        } else {
            WaitForCut(^BOOL{ return [EvaluateCut(controller.web, @"window.__qaPage===1 && !GameInterface.isPaused()") isEqual:@YES]; },
                       @"Successful background retry restores the same game without reloading");
        }
        NSCAssert([CutSave(@{@"operation":@"read", @"key":@"CTR"})[@"value"] isKindOfClass:NSString.class],
                  @"Stored progress is durable after retry");
    }
    [controller.view removeFromSuperview];
    XanaduWebGameController *interrupted = OpenCountedCut(container, gamePath);
    WaitForCut(^BOOL{ return interrupted.ready; }, @"Offline game ready for process-loss recovery");
    interrupted.cutRetryPending = YES;
    interrupted.cutWriteFailed = YES;
    [interrupted webViewWebContentProcessDidTerminate:interrupted.web];
    NSCAssert(interrupted.fault && !interrupted.ready && !interrupted.cutWriteFailed && !interrupted.cutRetryPending,
              @"A lost WebKit process exposes reload independently of any old pending write");
    [interrupted retry];
    WaitForCut(^BOOL{ return interrupted.ready && !interrupted.fault; }, @"Actual replacement document restores from the durable save");
    [interrupted finish:nil];
    [interrupted.view removeFromSuperview];
}
