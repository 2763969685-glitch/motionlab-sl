#import <Foundation/Foundation.h>
#import <CoreGraphics/CoreGraphics.h>
#import <CoreText/CoreText.h>
#import <Metal/Metal.h>
#define pi fhpi
#include "Shots.h"
#include "Stage.h"
#undef pi
static id<MTLTexture> titles(id<MTLDevice> dev) {
    int w=2048,h=4096;
    std::vector<unsigned char> a(w*h);
    auto cs=CGColorSpaceCreateDeviceGray();
    CGContextRef ctx=CGBitmapContextCreate(a.data(),w,h,8,w,cs,kCGImageAlphaNone);
    CGContextSetGrayFillColor(ctx,1,1);CGContextSetGrayStrokeColor(ctx,1,1);CGContextSetShouldAntialias(ctx,true);
    NSArray *lines=@[@"雾港",@"F O G    H A R B O R",@"北 辰",@"潮 汐",@"拾 陆",@"远 山",@"01    /    NORTH",@"02    /    TIDE",@"03    /    SIXTEEN",@"04    /    RIDGE",@"九 尾 狐",@"M T F   /   E P S I L O N — 1 1",@"NTF",@"CAPTAIN",@"04",@"E-11"];
    for(int j=0;j<lines.count;j++){
        NSString *name=(j==0?@"STXingkai-SC-Bold":j==10||(j>=2&&j<6)?@"PingFangSC-Semibold":@"Menlo-Bold");
        CTFontRef font=CTFontCreateWithName((__bridge CFStringRef)name,150,nullptr);
        if(j==0){auto nm=CTFontCopyPostScriptName(font);NSLog(@"Title font %@",(__bridge NSString *)nm);CFRelease(nm);}
        NSAttributedString *s=[[NSAttributedString alloc]initWithString:lines[j] attributes:@{(__bridge id)kCTFontAttributeName:(__bridge id)font,(__bridge id)kCTForegroundColorFromContextAttributeName:@YES}];
        auto line=CTLineCreateWithAttributedString((__bridge CFAttributedStringRef)s);
        CGRect b=CTLineGetBoundsWithOptions(line,kCTLineBoundsUseGlyphPathBounds);
        CGContextSaveGState(ctx);CGContextTranslateCTM(ctx,32,h-256*(j+1)+16);CGContextScaleCTM(ctx,1984/b.size.width,224/b.size.height);
        CGContextSetTextPosition(ctx,-b.origin.x,-b.origin.y);CTLineDraw(line,ctx);CGContextRestoreGState(ctx);
        CFRelease(font);CFRelease(line);
    }
    auto desc=[MTLTextureDescriptor texture2DDescriptorWithPixelFormat:MTLPixelFormatR8Unorm width:w height:h mipmapped:YES];
    desc.storageMode=MTLStorageModeShared;desc.usage=MTLTextureUsageShaderRead;
    auto tex=[dev newTextureWithDescriptor:desc];[tex replaceRegion:MTLRegionMake2D(0,0,w,h) mipmapLevel:0 withBytes:a.data() bytesPerRow:w];
    CGColorSpaceRelease(cs);CGContextRelease(ctx);return tex;
}
int main(int argc,char **argv){@autoreleasepool{
    if(argc<6){fprintf(stderr,"Film width height fps t0 count [shutterSamples] [additional preview times...]\n");return 1;}
    int w=atoi(argv[1]),h=atoi(argv[2]),fps=atoi(argv[3]),count=atoi(argv[5]),samples=argc>6?atoi(argv[6]):1;
    double t0=atof(argv[4]);if(argc>7)count=argc-6;
    id<MTLDevice> dev=MTLCreateSystemDefaultDevice();if(!dev)return 2;
    auto queue=[dev newCommandQueue];
    NSError *err=nil;NSString *src=[NSString stringWithContentsOfFile:@"Grade.metal" encoding:NSUTF8StringEncoding error:&err];
    id<MTLLibrary> lib=[dev newLibraryWithSource:src options:nil error:&err];if(!lib){NSLog(@"%@",err);return 3;}
    auto rp=[&](NSString *vs,NSString *fs){
        MTLRenderPipelineDescriptor *d=[MTLRenderPipelineDescriptor new];d.vertexFunction=[lib newFunctionWithName:vs];
        d.depthAttachmentPixelFormat=MTLPixelFormatDepth32Float;
        if(fs){d.fragmentFunction=[lib newFunctionWithName:fs];d.colorAttachments[0].pixelFormat=MTLPixelFormatRGBA16Float;}
        NSError *e=nil;auto st=[dev newRenderPipelineStateWithDescriptor:d error:&e];if(!st){NSLog(@"%@",e);exit(4);}return st;
    };
    auto mesh=rp(@"projectMesh",@"shade"),shadow=rp(@"shadowMesh",nil),sky=rp(@"fullscreen",@"atmosphere");
    auto post=[dev newComputePipelineStateWithFunction:[lib newFunctionWithName:@"finish"] error:&err];if(!post){NSLog(@"%@",err);return 5;}
    auto tex=[&](MTLPixelFormat f,int ww,int hh,bool mip){
        auto td=[MTLTextureDescriptor texture2DDescriptorWithPixelFormat:f width:ww height:hh mipmapped:mip];
        td.storageMode=MTLStorageModePrivate;td.usage=MTLTextureUsageRenderTarget|MTLTextureUsageShaderRead|MTLTextureUsageShaderWrite;
        if(f==MTLPixelFormatDepth32Float)td.usage=MTLTextureUsageRenderTarget|MTLTextureUsageShaderRead;
        return [dev newTextureWithDescriptor:td];
    };
    int k=w>1350?3072:1536;
    auto smap=tex(MTLPixelFormatDepth32Float,k,k,false),z=tex(MTLPixelFormatDepth32Float,w,h,false);
    const char *file=getenv("STUDIO_TAPE");
    replay::Tape tape;
    if(file)tape=replay::read(file);
    auto beauty=tex(MTLPixelFormatRGBA16Float,w,h,true),atlas=titles(dev),accum=tex(MTLPixelFormatRGBA16Float,w,h,false);
    auto mip=[](id<MTLCommandBuffer> cb,id<MTLTexture> t){auto b=[cb blitCommandEncoder];[b generateMipmapsForTexture:t];[b endEncoding];};
    auto cb0=[queue commandBuffer];mip(cb0,atlas);[cb0 commit];
    MTLDepthStencilDescriptor *ds=[MTLDepthStencilDescriptor new];ds.depthCompareFunction=MTLCompareFunctionLessEqual;ds.depthWriteEnabled=YES;
    auto depth=[dev newDepthStencilStateWithDescriptor:ds];
    id<MTLBuffer> landscape=nil;int landCount=0;
    verts.reserve(1220000);
    id<MTLBuffer> out[3],buf[3][6];id<MTLCommandBuffer> pend[3]={nil,nil,nil};
    if(samples>6||samples<1)return 10;
    for(int j=0;j<3;j++){
        out[j]=[dev newBufferWithLength:w*h*4 options:MTLResourceStorageModeShared];
        for(int l=0;l<samples;l++)buf[j][l]=[dev newBufferWithLength:1220000*sizeof(Vert) options:MTLResourceStorageModeShared];
    }
    double start=CFAbsoluteTimeGetCurrent();
    for(int i=0;i<count+3;i++) @autoreleasepool {
        int j=i%3;
        if(pend[j]){
            [pend[j] waitUntilCompleted];if(pend[j].error){NSLog(@"%@",pend[j].error);return 6;}
            if(fwrite(out[j].contents,4,w*h,stdout)!=(size_t)w*h)return 7;
        }
        if(i>=count)continue;
        auto cb=[queue commandBuffer];
        for(int l=0;l<samples;l++) {
            float t=(argc>7?(i?atof(argv[6+i]):t0):t0+i/(double)fps)+(l+.5f)/samples*.65f/fps;
            if(!file&&t>=18.36f&&!landscape){
                verts.clear();harbor();landCount=(int)verts.size();
                if(landCount)landscape=[dev newBufferWithBytes:verts.data() length:sizeof(Vert)*landCount options:MTLResourceStorageModeShared];
                fprintf(stderr,"Harbor %d faces\n",landCount/3);
            }
            Uniform q={};verts.clear();if(file)replay::project(tape,q,t,w,h);else shoot(q,t,w,h);
            q.gate.z=l;q.gate.w=samples;
            // Rotated supersampling grid, integrated over a finite exposure.
            if(samples==4){
                static const float x[]={-.375f,.125f,-.125f,.375f},y[]={-.125f,-.375f,.375f,.125f};
                auto jitter=matrix_identity_float4x4;
                jitter.columns[3].x=2*x[l]/w;jitter.columns[3].y=2*y[l]/h;
                q.vp=jitter*q.vp;
            }
            size_t size=verts.size()*sizeof(Vert);if(size>buf[j][l].length){fprintf(stderr,"Mesh exceeds frame buffer\n");return 9;}
            memcpy(buf[j][l].contents,verts.data(),size);
            for(int pass=0;pass<2;pass++){
                auto d=[MTLRenderPassDescriptor renderPassDescriptor];
                d.depthAttachment.texture=pass?z:smap;d.depthAttachment.clearDepth=1.;d.depthAttachment.loadAction=MTLLoadActionClear;d.depthAttachment.storeAction=MTLStoreActionStore;
                if(pass){d.colorAttachments[0].texture=beauty;d.colorAttachments[0].loadAction=MTLLoadActionClear;d.colorAttachments[0].storeAction=MTLStoreActionStore;}
                auto enc=[cb renderCommandEncoderWithDescriptor:d];[enc setDepthStencilState:depth];
                [enc setVertexBuffer:buf[j][l] offset:0 atIndex:0];[enc setVertexBytes:&q length:sizeof(q) atIndex:1];
                if(pass){[enc setFragmentBytes:&q length:sizeof(q) atIndex:1];[enc setFragmentTexture:smap atIndex:0];[enc setFragmentTexture:atlas atIndex:1];}
                else [enc setDepthBias:.0006 slopeScale:1.6 clamp:.005];
                [enc setRenderPipelineState:(pass?mesh:shadow)];
                [enc drawPrimitives:MTLPrimitiveTypeTriangle vertexStart:0 vertexCount:verts.size()];
                if(pass){
                    if(t>=18.36f&&landscape){[enc setVertexBuffer:landscape offset:0 atIndex:0];[enc drawPrimitives:MTLPrimitiveTypeTriangle vertexStart:0 vertexCount:landCount];}
                    [enc setRenderPipelineState:sky];[enc drawPrimitives:MTLPrimitiveTypeTriangle vertexStart:0 vertexCount:3];
                }
                [enc endEncoding];
            }
            mip(cb,beauty);
            auto a=[cb computeCommandEncoder];[a setComputePipelineState:post];[a setBytes:&q length:sizeof(q) atIndex:0];[a setBuffer:out[j] offset:0 atIndex:1];
            [a setTexture:beauty atIndex:0];[a setTexture:z atIndex:1];[a setTexture:atlas atIndex:2];[a setTexture:accum atIndex:3];
            [a dispatchThreads:MTLSizeMake(w,h,1) threadsPerThreadgroup:MTLSizeMake(16,8,1)];[a endEncoding];
        }
        [cb commit];pend[j]=cb;
        if(i%30==0&&i)fprintf(stderr,"%d/%d (%.2f fps)\n",i,count,i/(CFAbsoluteTimeGetCurrent()-start));
    }
    fprintf(stderr,"Rendered %d frames in %.2fs\n",count,CFAbsoluteTimeGetCurrent()-start);return 0;
}}
