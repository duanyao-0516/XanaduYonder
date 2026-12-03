#import <UIKit/UIKit.h>
#include "UnityInterface.h"

extern "C" float XanaduWindowShortSidePoints()
{
    UIView *view = UnityGetGLView();
    if (view == nil) return 0;
    CGSize size = view.bounds.size;
    return (float)MIN(size.width, size.height);
}
