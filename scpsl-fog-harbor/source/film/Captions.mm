#import <Foundation/Foundation.h>
#import <CoreGraphics/CoreGraphics.h>
#import <CoreText/CoreText.h>
#include <vector>
#include <algorithm>

// Convert the actual plugin export to an unassociated RGBA layer at 12 Hz.
static void draw(CGContextRef ctx, NSDictionary *row){
    CGFloat x=[row[@"x"] doubleValue], y=1080.-[row[@"y"] doubleValue];
    CGFloat width=[row[@"w"] doubleValue], h=[row[@"h"] doubleValue];
    CGFloat alpha=[row[@"alpha"] doubleValue];
    NSString *text=row[@"text"],*align=row[@"align"];
    const char *rgb=[row[@"c"] UTF8String];
    int hex=(int)strtol(rgb+1,nullptr,16);
    CGContextSaveGState(ctx);
    CGContextSetAlpha(ctx,alpha);
    CGContextSetRGBFillColor(ctx,(hex>>16)/255.,(hex>>8&255)/255.,(hex&255)/255.,1.);
    CGColorRef shade=CGColorCreateGenericRGB(.003,.037,.069,.98);
    CGContextSetShadowWithColor(ctx,CGSizeMake(0,-1.9),5.3,shade);
    if(text.length==0){
        CGContextFillRect(ctx,CGRectMake(x-width*.5,y-h*.5,width,h));
    }else{
        const bool ideograph=![text canBeConvertedToEncoding:NSASCIIStringEncoding];
        NSString* name=ideograph?@"PingFangSC-Semibold":@"HelveticaNeue-Bold";
        CTFontRef font=CTFontCreateWithName((__bridge CFStringRef)name,h,nullptr);
        NSAttributedString *value=[[NSAttributedString alloc] initWithString:text attributes:@{
            (__bridge id)kCTFontAttributeName:(__bridge id)font,
            (__bridge id)kCTForegroundColorFromContextAttributeName:@YES}];
        CTLineRef line=CTLineCreateWithAttributedString((__bridge CFAttributedStringRef)value);
        CGRect b=CTLineGetBoundsWithOptions(line,kCTLineBoundsUseGlyphPathBounds);
        bool left=[align isEqual:@"left"],right=[align isEqual:@"right"];
        CGFloat maxWidth=left||right?424.:(y>900?234.:x==960?280.:270.);
        CGFloat scaleX=std::min(1., maxWidth/std::max(1.,b.size.width));
        CGContextTranslateCTM(ctx,x,y);
        CGContextScaleCTM(ctx,scaleX,1.);
        CGFloat ox=-b.origin.x-(left?0:(right?b.size.width:.5*b.size.width)),oy=-CGRectGetMidY(b);
        CGContextSetRGBStrokeColor(ctx,.016,.047,.079,.76);
        CGContextSetLineJoin(ctx,kCGLineJoinRound);
        CGContextSetLineWidth(ctx,h<=26?1.9:2.35);
        CGContextSetTextDrawingMode(ctx,kCGTextStroke);
        CGContextSetTextPosition(ctx,ox,oy);
        CTLineDraw(line,ctx);
        CGContextSetShadowWithColor(ctx, CGSizeZero,0,NULL);
        CGContextSetTextDrawingMode(ctx,kCGTextFill);
        CGContextSetTextPosition(ctx,ox,oy);
        CTLineDraw(line,ctx);
        CFRelease(font);CFRelease(line);
    }
    CGColorRelease(shade);
    CGContextRestoreGState(ctx);
}
int main(int argc,char**argv){@autoreleasepool {
    if(argc<2)return 1;
    NSData *data=[NSData dataWithContentsOfFile:[NSString stringWithUTF8String:argv[1]]];
    if(!data)return 2;
    NSDictionary *film=[NSJSONSerialization JSONObjectWithData:data options:0 error:nil];
    NSArray *frames=film[@"frames"];
    if(frames.count!=258 || [film[@"fps"] intValue]!=12)return 3;
    std::vector<unsigned char> image(1920*1080*4);
    auto space=CGColorSpaceCreateWithName(kCGColorSpaceSRGB);
    auto ctx=CGBitmapContextCreate(image.data(),1920,1080,8,1920*4,space,kCGImageAlphaPremultipliedLast|kCGBitmapByteOrder32Big);
    for(NSDictionary *frame in frames)@autoreleasepool {
        CGContextClearRect(ctx,CGRectMake(0,0,1920,1080));
        for(NSDictionary *row in frame[@"layers"])draw(ctx,row);
        CGContextFlush(ctx);
        for(size_t i=0;i<image.size();i+=4){
            int a=image[i+3];
            if(a>0&&a<255)for(int j=0;j<3;j++)
                image[i+j]=std::min(255,(image[i+j]*255+a/2)/a);
        }
        if(fwrite(image.data(),1,image.size(),stdout)!=image.size())return 4;
    }
    CGContextRelease(ctx);
    CGColorSpaceRelease(space);
    return 0;
}}
